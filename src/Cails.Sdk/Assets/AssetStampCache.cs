using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Cails.Sdk.Assets.Types;

namespace Cails.Sdk.Assets;

/// <summary>
/// Incrementally hashes and Brotli-compresses frontend static assets into an intermediate staging directory,
/// skipping recompression whenever source file length and UTC write timestamp match the cached manifest.
/// </summary>
public static class AssetStampCache
{
    private const string ManifestFileName = "embed.cache";
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Processes <paramref name="inputs"/> into <paramref name="intermediateDir"/> and updates the stamp cache.</summary>
    public static (IReadOnlyList<AssetStampInfo> Entries, int RecompressedCount, int ReusedCount) Process(
        IReadOnlyList<(string Route, string FullPath)> inputs,
        string intermediateDir)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentException.ThrowIfNullOrWhiteSpace(intermediateDir);

        Directory.CreateDirectory(intermediateDir);
        var manifestPath = Path.Combine(intermediateDir, ManifestFileName);
        var previous = LoadManifest(manifestPath);

        var entries = new List<AssetStampInfo>(inputs.Count);
        var recompressed = 0;
        var reused = 0;

        foreach (var (rawRoute, fullPath) in inputs.OrderBy(i => i.Route, StringComparer.Ordinal))
        {
            if (!File.Exists(fullPath)) { continue; }

            var route = NormalizeRoute(rawRoute);
            var fi = new FileInfo(fullPath);
            var length = fi.Length;
            var ticks = fi.LastWriteTimeUtc.Ticks;

            if (previous.TryGetValue(route, out var cached)
                && cached.Length == length
                && cached.LastWriteUtcTicks == ticks
                && File.Exists(cached.StagedFilePath))
            {
                entries.Add(cached);
                reused++;
                continue;
            }

            var rawBytes = File.ReadAllBytes(fullPath);
            var shaHex = Convert.ToHexStringLower(SHA256.HashData(rawBytes));
            var contentType = AssetMimeLookup.ResolveContentType(route);
            var isBrotli = false;
            var payload = rawBytes;

            if (AssetMimeLookup.IsCompressible(route) && rawBytes.Length > 0)
            {
                var compressed = CompressBrotli(rawBytes);
                if (compressed.Length < rawBytes.Length)
                {
                    payload = compressed;
                    isBrotli = true;
                }
            }

            var sanitized = SanitizeResourceSegment(route);
            var ext = isBrotli ? ".br" : ".raw";
            var stagedFileName = $"{shaHex[..12]}_{sanitized}{ext}";
            var stagedFullPath = Path.Combine(intermediateDir, stagedFileName);
            File.WriteAllBytes(stagedFullPath, payload);

            var resourceName = $"cails.asset.{shaHex[..12]}.{sanitized}{ext}";
            entries.Add(new AssetStampInfo(route, length, ticks, shaHex, contentType, isBrotli, resourceName, stagedFullPath));
            recompressed++;
        }

        SaveManifest(manifestPath, entries);
        return (entries, recompressed, reused);
    }

    private static byte[] CompressBrotli(byte[] rawBytes)
    {
        using var ms = new MemoryStream(rawBytes.Length);
        using (var brotli = new BrotliStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            brotli.Write(rawBytes, 0, rawBytes.Length);
        }

        return ms.ToArray();
    }

    private static string NormalizeRoute(string rawRoute)
    {
        var normalized = rawRoute.Replace('\\', '/').Trim();
        return normalized.StartsWith('/') ? normalized : "/" + normalized.TrimStart('/');
    }

    private static string SanitizeResourceSegment(string route)
    {
        var sb = new StringBuilder(route.Length);
        foreach (var ch in route.TrimStart('/'))
        {
            sb.Append(char.IsLetterOrDigit(ch) || ch is '.' or '-' or '_' ? ch : '_');
        }

        return sb.Length == 0 ? "root" : sb.ToString();
    }

    private static Dictionary<string, AssetStampInfo> LoadManifest(string manifestPath)
    {
        var map = new Dictionary<string, AssetStampInfo>(StringComparer.Ordinal);
        if (!File.Exists(manifestPath)) { return map; }

        foreach (var line in File.ReadAllLines(manifestPath, Utf8NoBom))
        {
            if (string.IsNullOrWhiteSpace(line)) { continue; }
            var parts = line.Split('\t');
            if (parts.Length != 8) { continue; }
            if (!long.TryParse(parts[1], CultureInfo.InvariantCulture, out var length)) { continue; }
            if (!long.TryParse(parts[2], CultureInfo.InvariantCulture, out var ticks)) { continue; }
            if (!bool.TryParse(parts[5], out var isBrotli)) { continue; }

            map[parts[0]] = new AssetStampInfo(parts[0], length, ticks, parts[3], parts[4], isBrotli, parts[6], parts[7]);
        }

        return map;
    }

    private static void SaveManifest(string manifestPath, List<AssetStampInfo> entries)
    {
        var sb = new StringBuilder(entries.Count * 96);
        foreach (var e in entries)
        {
            sb.Append(e.Route).Append('\t')
              .Append(e.Length.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(e.LastWriteUtcTicks.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(e.Sha256Hex).Append('\t')
              .Append(e.ContentType).Append('\t')
              .Append(e.IsBrotliCompressed ? "true" : "false").Append('\t')
              .Append(e.ResourceName).Append('\t')
              .Append(e.StagedFilePath).Append('\n');
        }

        File.WriteAllText(manifestPath, sb.ToString(), Utf8NoBom);
    }
}
