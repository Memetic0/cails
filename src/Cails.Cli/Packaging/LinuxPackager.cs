using System.Globalization;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Builds Linux distribution bundles: Debian <c>.deb</c> packages and freedesktop <c>.AppDir</c> / <c>.AppImage</c> layouts.
/// </summary>
public static class LinuxPackager
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly UnixFileMode Mode0644 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    private static readonly UnixFileMode Mode0755 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
        UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    /// <summary>Packages a Linux binary into either a <c>.deb</c> archive or an <c>.AppDir</c>/<c>.AppImage</c>.</summary>
    public static string Package(PackageBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!File.Exists(options.BinaryPath))
        {
            throw new FileNotFoundException($"Compiled binary not found at '{options.BinaryPath}'.", options.BinaryPath);
        }

        return options.Format == PackageFormat.LinuxAppImage
            ? PackageAppDir(options)
            : PackageDeb(options);
    }

    /// <summary>Builds a Debian <c>.deb</c> archive containing binary, <c>.desktop</c> file, and hicolor icon.</summary>
    public static string PackageDeb(PackageBuildOptions options)
    {
        Directory.CreateDirectory(options.OutputDirectory);
        var binaryBytes = File.ReadAllBytes(options.BinaryPath);
        var desktopBytes = Utf8NoBom.GetBytes(GenerateDesktopEntry(options));
        var (iconBytes, isPng) = LoadIcon(options);
        var iconArchivePath = isPng
            ? $"./usr/share/icons/hicolor/256x256/apps/{options.Slug}.png"
            : $"./usr/share/icons/hicolor/scalable/apps/{options.Slug}.svg";

        var debArch = MapDebianArchitecture(options.Architecture);
        var installedSizeKb = Math.Max(1L, (binaryBytes.Length + desktopBytes.Length + iconBytes.Length + 1023L) / 1024L);
        var control = GenerateDebianControl(options, debArch, installedSizeKb);

        var debPath = Path.Combine(options.OutputDirectory, $"{options.Slug}_{options.Version}_{debArch}.deb");
        var files = new List<(string ArchivePath, byte[] Content, UnixFileMode Mode)>
        {
            ($"./usr/bin/{options.Slug}", binaryBytes, Mode0755),
            ($"./usr/share/applications/{options.Slug}.desktop", desktopBytes, Mode0644),
            (iconArchivePath, iconBytes, Mode0644),
        };

        DebArchiveBuilder.BuildDeb(debPath, control, files);
        return debPath;
    }

    /// <summary>Builds a freedesktop <c>.AppDir</c> and invokes <c>appimagetool</c> when installed on Linux.</summary>
    public static string PackageAppDir(PackageBuildOptions options)
    {
        var appDir = Path.Combine(options.OutputDirectory, $"{options.ProjectName}.AppDir");
        var binDir = Path.Combine(appDir, "usr", "bin");
        var appsDir = Path.Combine(appDir, "usr", "share", "applications");
        var (iconBytes, isPng) = LoadIcon(options);
        var iconExt = isPng ? ".png" : ".svg";
        var iconsDir = isPng
            ? Path.Combine(appDir, "usr", "share", "icons", "hicolor", "256x256", "apps")
            : Path.Combine(appDir, "usr", "share", "icons", "hicolor", "scalable", "apps");

        Directory.CreateDirectory(binDir);
        Directory.CreateDirectory(appsDir);
        Directory.CreateDirectory(iconsDir);

        var targetBin = Path.Combine(binDir, options.Slug);
        File.Copy(options.BinaryPath, targetBin, overwrite: true);
        SetExecutable(targetBin);

        var desktopContent = GenerateDesktopEntry(options);
        File.WriteAllText(Path.Combine(appDir, $"{options.Slug}.desktop"), desktopContent, Utf8NoBom);
        File.WriteAllText(Path.Combine(appsDir, $"{options.Slug}.desktop"), desktopContent, Utf8NoBom);

        File.WriteAllBytes(Path.Combine(appDir, $"{options.Slug}{iconExt}"), iconBytes);
        File.WriteAllBytes(Path.Combine(iconsDir, $"{options.Slug}{iconExt}"), iconBytes);

        var appRunPath = Path.Combine(appDir, "AppRun");
        File.WriteAllText(
            appRunPath,
            $"#!/bin/sh\nset -eu\nHERE=\"$(dirname \"$(readlink -f \"$0\")\")\"\nexec \"$HERE/usr/bin/{options.Slug}\" \"$@\"\n",
            Utf8NoBom);
        SetExecutable(appRunPath);

        if (OperatingSystem.IsLinux())
        {
            var appImageArch = MapAppImageArchitecture(options.Architecture);
            var appImagePath = Path.Combine(options.OutputDirectory, $"{options.Slug}-{options.Version}-{appImageArch}.AppImage");
            var env = new Dictionary<string, string>(StringComparer.Ordinal) { ["ARCH"] = appImageArch };
            var tool = PackagingToolRunner.Run("appimagetool", [appDir, appImagePath], options.OutputDirectory, TimeSpan.FromMinutes(2), env);
            if (tool.ToolFound)
            {
                if (tool.ExitCode != 0 || tool.TimedOut || !File.Exists(appImagePath))
                {
                    throw new InvalidOperationException(PackagingToolRunner.FormatFailure("appimagetool", tool));
                }

                return appImagePath;
            }
        }

        return appDir;
    }

    /// <summary>Generates a freedesktop.org <c>.desktop</c> application entry.</summary>
    public static string GenerateDesktopEntry(PackageBuildOptions options) => $"""
        [Desktop Entry]
        Type=Application
        Name={SanitizeSingleLine(options.ProjectName)}
        Comment={SanitizeSingleLine(options.Description)}
        Exec=/usr/bin/{SanitizeSingleLine(options.Slug)} %U
        Icon={SanitizeSingleLine(options.Slug)}
        Terminal=false
        Categories=Utility;Development;
        StartupWMClass={SanitizeSingleLine(options.ApplicationId)}
        """;

    private static string GenerateDebianControl(PackageBuildOptions options, string debArch, long installedSizeKb) => string.Join('\n',
        $"Package: {SanitizeSingleLine(options.Slug)}",
        $"Version: {SanitizeSingleLine(options.Version)}",
        "Section: utils",
        "Priority: optional",
        $"Architecture: {debArch}",
        $"Installed-Size: {installedSizeKb.ToString(CultureInfo.InvariantCulture)}",
        "Depends: libwebkit2gtk-4.1-0, libgtk-3-0",
        "Maintainer: Cails Packager <maintainers@cails.e2e.one>",
        $"Description: {SanitizeSingleLine(options.Description)}");

    private static string SanitizeSingleLine(string value)
        => value.Replace('\r', ' ').Replace('\n', ' ').Replace('\0', ' ').Trim();

    private static string MapDebianArchitecture(string arch) => arch.ToLowerInvariant() switch
    {
        "arm64" or "aarch64" => "arm64",
        "x86" => "i386",
        _ => "amd64",
    };

    private static string MapAppImageArchitecture(string arch) => arch.ToLowerInvariant() switch
    {
        "arm64" or "aarch64" => "aarch64",
        "x86" => "i686",
        _ => "x86_64",
    };

    private static (byte[] Bytes, bool IsPng) LoadIcon(PackageBuildOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.IconPath) && File.Exists(options.IconPath))
        {
            var bytes = File.ReadAllBytes(options.IconPath);
            var isPng = options.IconPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                || (bytes.Length >= PngMagic.Length && bytes.AsSpan(0, PngMagic.Length).SequenceEqual(PngMagic));
            return (bytes, isPng);
        }

        const string defaultSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 64\"><rect width=\"64\" height=\"64\" rx=\"14\" fill=\"#0ea5e9\"/><text x=\"32\" y=\"42\" text-anchor=\"middle\" font-family=\"sans-serif\" font-size=\"30\" fill=\"#ffffff\">C</text></svg>";
        return (Utf8NoBom.GetBytes(defaultSvg), false);
    }

    private static void SetExecutable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, Mode0755);
        }
    }
}
