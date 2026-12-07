using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Cails.Cli.Packaging;

/// <summary>
/// Pure-.NET builder for standard Debian <c>.deb</c> (<c>ar</c> v2.0) packages containing
/// <c>debian-binary</c>, <c>control.tar.gz</c>, and <c>data.tar.gz</c> with zero external tool dependency.
/// </summary>
public static class DebArchiveBuilder
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly byte[] ArMagic = Encoding.ASCII.GetBytes("!<arch>\n");
    private static readonly byte[] DebianBinaryPayload = Encoding.ASCII.GetBytes("2.0\n");
    private const long DeterministicEpoch = 1_700_000_000L;

    /// <summary>Writes a valid Debian <c>.deb</c> archive to <paramref name="outputDebPath"/>.</summary>
    public static void BuildDeb(
        string outputDebPath,
        string controlContent,
        IReadOnlyList<(string ArchivePath, byte[] Content, UnixFileMode Mode)> dataFiles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDebPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(controlContent);
        ArgumentNullException.ThrowIfNull(dataFiles);

        var dir = Path.GetDirectoryName(outputDebPath);
        if (!string.IsNullOrWhiteSpace(dir)) { Directory.CreateDirectory(dir); }

        var controlBytes = Utf8NoBom.GetBytes(controlContent.EndsWith('\n') ? controlContent : controlContent + "\n");
        var controlTarGz = BuildTarGz([("./control", controlBytes, Mode0644)]);
        var dataTarGz = BuildTarGz(dataFiles);

        using var fs = new FileStream(outputDebPath, FileMode.Create, FileAccess.Write, FileShare.None);
        fs.Write(ArMagic);
        WriteArMember(fs, "debian-binary", DebianBinaryPayload);
        WriteArMember(fs, "control.tar.gz", controlTarGz);
        WriteArMember(fs, "data.tar.gz", dataTarGz);
    }

    private static byte[] BuildTarGz(IReadOnlyList<(string ArchivePath, byte[] Content, UnixFileMode Mode)> files)
    {
        using var gzipBuffer = new MemoryStream();
        using (var gzip = new GZipStream(gzipBuffer, CompressionLevel.Optimal, leaveOpen: true))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true))
        {
            var addedDirs = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (rawPath, content, mode) in files.OrderBy(f => f.ArchivePath, StringComparer.Ordinal))
            {
                var entryPath = rawPath.StartsWith("./", StringComparison.Ordinal)
                    ? rawPath
                    : "./" + rawPath.TrimStart('/');

                EnsureParentDirectories(tar, entryPath, addedDirs);

                var entry = new PaxTarEntry(TarEntryType.RegularFile, entryPath)
                {
                    Mode = mode,
                    ModificationTime = DateTimeOffset.FromUnixTimeSeconds(DeterministicEpoch),
                    DataStream = new MemoryStream(content, writable: false),
                };

                tar.WriteEntry(entry);
            }
        }

        return gzipBuffer.ToArray();
    }

    private static void EnsureParentDirectories(TarWriter tar, string entryPath, HashSet<string> addedDirs)
    {
        var trimmed = entryPath.StartsWith("./", StringComparison.Ordinal) ? entryPath[2..] : entryPath;
        var parts = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = ".";
        for (var i = 0; i < parts.Length - 1; i++)
        {
            current = $"{current}/{parts[i]}";
            var dirEntryName = current + "/";
            if (addedDirs.Add(dirEntryName))
            {
                var dirEntry = new PaxTarEntry(TarEntryType.Directory, dirEntryName)
                {
                    Mode = Mode0755,
                    ModificationTime = DateTimeOffset.FromUnixTimeSeconds(DeterministicEpoch),
                };
                tar.WriteEntry(dirEntry);
            }
        }
    }

    private static void WriteArMember(Stream stream, string memberName, byte[] payload)
    {
        var header = string.Format(
            CultureInfo.InvariantCulture,
            "{0,-16}{1,-12}{2,-6}{3,-6}{4,-8}{5,-10}`\n",
            memberName,
            DeterministicEpoch,
            0,
            0,
            "100644",
            payload.Length);

        var headerBytes = Encoding.ASCII.GetBytes(header);
        if (headerBytes.Length != 60)
        {
            throw new InvalidOperationException($"Invalid ar header length {headerBytes.Length} for '{memberName}'.");
        }

        stream.Write(headerBytes);
        stream.Write(payload);
        if ((payload.Length & 1) == 1)
        {
            stream.WriteByte((byte)'\n');
        }
    }

    private static readonly UnixFileMode Mode0644 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    private static readonly UnixFileMode Mode0755 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
        UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
}
