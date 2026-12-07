using System.Globalization;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Builds Linux distribution bundles: Debian <c>.deb</c> packages and freedesktop <c>.AppDir</c> / AppImage layouts.
/// </summary>
public static class LinuxPackager
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly UnixFileMode Mode0644 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    private static readonly UnixFileMode Mode0755 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
        UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    /// <summary>Packages a Linux binary into either a <c>.deb</c> archive or an <c>.AppDir</c> directory.</summary>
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
        var iconBytes = LoadIconBytes(options);

        var debArch = MapDebianArchitecture(options.Architecture);
        var installedSizeKb = Math.Max(1L, (binaryBytes.Length + desktopBytes.Length + iconBytes.Length + 1023L) / 1024L);
        var control = GenerateDebianControl(options, debArch, installedSizeKb);

        var debPath = Path.Combine(options.OutputDirectory, $"{options.Slug}_{options.Version}_{debArch}.deb");
        var files = new List<(string ArchivePath, byte[] Content, UnixFileMode Mode)>
        {
            ($"./usr/bin/{options.Slug}", binaryBytes, Mode0755),
            ($"./usr/share/applications/{options.Slug}.desktop", desktopBytes, Mode0644),
            ($"./usr/share/icons/hicolor/scalable/apps/{options.Slug}.svg", iconBytes, Mode0644),
        };

        DebArchiveBuilder.BuildDeb(debPath, control, files);
        return debPath;
    }

    /// <summary>Builds a freedesktop AppImage <c>.AppDir</c> directory with executable <c>AppRun</c>.</summary>
    public static string PackageAppDir(PackageBuildOptions options)
    {
        var appDir = Path.Combine(options.OutputDirectory, $"{options.ProjectName}.AppDir");
        var binDir = Path.Combine(appDir, "usr", "bin");
        var appsDir = Path.Combine(appDir, "usr", "share", "applications");
        var iconsDir = Path.Combine(appDir, "usr", "share", "icons", "hicolor", "scalable", "apps");

        Directory.CreateDirectory(binDir);
        Directory.CreateDirectory(appsDir);
        Directory.CreateDirectory(iconsDir);

        var targetBin = Path.Combine(binDir, options.Slug);
        File.Copy(options.BinaryPath, targetBin, overwrite: true);
        SetExecutable(targetBin);

        var desktopContent = GenerateDesktopEntry(options);
        File.WriteAllText(Path.Combine(appDir, $"{options.Slug}.desktop"), desktopContent, Utf8NoBom);
        File.WriteAllText(Path.Combine(appsDir, $"{options.Slug}.desktop"), desktopContent, Utf8NoBom);

        var iconBytes = LoadIconBytes(options);
        File.WriteAllBytes(Path.Combine(appDir, $"{options.Slug}.svg"), iconBytes);
        File.WriteAllBytes(Path.Combine(iconsDir, $"{options.Slug}.svg"), iconBytes);

        var appRunPath = Path.Combine(appDir, "AppRun");
        File.WriteAllText(
            appRunPath,
            $"#!/bin/sh\nset -eu\nHERE=\"$(dirname \"$(readlink -f \"$0\")\")\"\nexec \"$HERE/usr/bin/{options.Slug}\" \"$@\"\n",
            Utf8NoBom);
        SetExecutable(appRunPath);

        return appDir;
    }

    /// <summary>Generates a freedesktop.org <c>.desktop</c> application entry.</summary>
    public static string GenerateDesktopEntry(PackageBuildOptions options) => $"""
        [Desktop Entry]
        Type=Application
        Name={options.ProjectName}
        Comment={options.Description}
        Exec=/usr/bin/{options.Slug} %U
        Icon={options.Slug}
        Terminal=false
        Categories=Utility;Development;
        StartupWMClass={options.ApplicationId}
        """;

    private static string GenerateDebianControl(PackageBuildOptions options, string debArch, long installedSizeKb) => string.Join('\n',
        $"Package: {options.Slug}",
        $"Version: {options.Version}",
        "Section: utils",
        "Priority: optional",
        $"Architecture: {debArch}",
        $"Installed-Size: {installedSizeKb.ToString(CultureInfo.InvariantCulture)}",
        "Depends: libwebkit2gtk-4.1-0, libgtk-3-0",
        "Maintainer: Cails Packager <maintainers@cails.e2e.one>",
        $"Description: {options.Description}");

    private static string MapDebianArchitecture(string arch) => arch.ToLowerInvariant() switch
    {
        "arm64" or "aarch64" => "arm64",
        "x86" => "i386",
        _ => "amd64",
    };

    private static byte[] LoadIconBytes(PackageBuildOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.IconPath) && File.Exists(options.IconPath))
        {
            return File.ReadAllBytes(options.IconPath);
        }

        const string defaultSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 64\"><rect width=\"64\" height=\"64\" rx=\"14\" fill=\"#0ea5e9\"/><text x=\"32\" y=\"42\" text-anchor=\"middle\" font-family=\"sans-serif\" font-size=\"30\" fill=\"#ffffff\">C</text></svg>";
        return Utf8NoBom.GetBytes(defaultSvg);
    }

    private static void SetExecutable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, Mode0755);
        }
    }
}
