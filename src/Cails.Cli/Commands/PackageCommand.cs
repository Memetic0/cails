using System.Runtime.InteropServices;
using Cails.Cli.Manifest;
using Cails.Cli.Packaging;
using Cails.Cli.Packaging.Types;
using Cails.Cli.Parsing;
using Cails.Cli.Parsing.Types;
using Cails.Cli.Scaffolding;

namespace Cails.Cli.Commands;

/// <summary>
/// Implements <c>cails package</c> creating OS-native bundles and installers (<c>.deb</c>, <c>.AppDir</c>, <c>.app</c>, <c>.dmg</c>, Windows NSIS/portable)
/// with optional redacted code-signing hooks.
/// </summary>
public sealed class PackageCommand : ICliCommand
{
    /// <inheritdoc />
    public string Name => "package";

    /// <inheritdoc />
    public string Description => "Create OS distribution packages (.deb, AppImage, .app, .dmg, Windows NSIS/portable) and run signing hooks.";

    /// <inheritdoc />
    public async Task<int> ExecuteAsync(CliCommandOptions options, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var loaded = ManifestLocator.Load(options.WorkingDirectory, options.GetValue("project", "p"));
        if (!loaded.IsValid || loaded.Manifest is null)
        {
            foreach (var err in loaded.Errors) { await stderr.WriteLineAsync(err).ConfigureAwait(false); }
            return 2;
        }

        var manifest = loaded.Manifest;
        var projectRoot = loaded.ProjectRoot;
        var format = ParseFormat(options.GetValue("format", "f"));
        var resolvedFormat = format == PackageFormat.Auto ? ResolveHostFormat() : format;

        var binaryPath = ResolveBinaryPath(options, projectRoot, manifest.Name);
        if (!File.Exists(binaryPath))
        {
            await stderr.WriteLineAsync($"Published binary not found at '{binaryPath}'. Run 'cails build' first or pass --binary <path>.").ConfigureAwait(false);
            return 2;
        }

        var outDir = options.GetValue("output", "o") is { } explicitOut
            ? Path.GetFullPath(Path.Combine(options.WorkingDirectory, explicitOut))
            : Path.GetFullPath(Path.Combine(projectRoot, "build", "packages"));
        Directory.CreateDirectory(outDir);

        var arch = options.GetValue("arch") ?? (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64");
        var version = options.GetValue("version") ?? (string.IsNullOrWhiteSpace(manifest.Version) ? "0.1.0" : manifest.Version);
        var description = options.GetValue("description") ?? $"{manifest.Name} desktop application powered by Cails";
        var iconPath = options.GetValue("icon");
        var slug = TemplateTokenSubstitutor.ToPackageSlug(manifest.Name);

        var pkgOptions = new PackageBuildOptions(
            manifest.Name, slug, manifest.Identifier, version, description, binaryPath, outDir, resolvedFormat, arch, iconPath);

        var artifactPath = resolvedFormat switch
        {
            PackageFormat.WindowsPortable or PackageFormat.WindowsNsis => WindowsPackager.Package(pkgOptions),
            PackageFormat.MacApp or PackageFormat.MacDmg => MacAppBundlePackager.Package(pkgOptions),
            PackageFormat.LinuxDeb or PackageFormat.LinuxAppImage => LinuxPackager.Package(pkgOptions),
            _ => throw new InvalidOperationException($"Unsupported package format '{resolvedFormat}'."),
        };

        await stdout.WriteLineAsync($"Packaged {resolvedFormat}: '{artifactPath}'").ConfigureAwait(false);

        if (options.HasFlag("sign") || options.HasFlag("dry-run-sign"))
        {
            var signResult = await SigningHookRunner.ExecuteAsync(
                artifactPath,
                resolvedFormat,
                dryRun: options.HasFlag("dry-run-sign"),
                ct: ct).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(signResult.RedactedOutput))
            {
                await stdout.WriteLineAsync(signResult.RedactedOutput.TrimEnd()).ConfigureAwait(false);
            }

            if (!signResult.Succeeded)
            {
                await stderr.WriteLineAsync($"Signing hook failed with exit code {signResult.ExitCode}.").ConfigureAwait(false);
                return signResult.ExitCode;
            }
        }

        return 0;
    }

    private static PackageFormat ParseFormat(string? raw) => raw?.ToLowerInvariant() switch
    {
        null or "" or "auto" => PackageFormat.Auto,
        "exe" or "portable" or "win-portable" => PackageFormat.WindowsPortable,
        "nsis" or "win-nsis" => PackageFormat.WindowsNsis,
        "app" or "mac-app" => PackageFormat.MacApp,
        "dmg" or "mac-dmg" => PackageFormat.MacDmg,
        "deb" or "linux-deb" => PackageFormat.LinuxDeb,
        "appimage" or "appdir" or "linux-appimage" => PackageFormat.LinuxAppImage,
        _ => throw new ArgumentException($"Unknown package format '{raw}'. Expected: auto, deb, appimage, app, dmg, exe, nsis."),
    };

    private static PackageFormat ResolveHostFormat()
    {
        if (OperatingSystem.IsWindows()) { return PackageFormat.WindowsNsis; }
        if (OperatingSystem.IsMacOS()) { return PackageFormat.MacApp; }
        return PackageFormat.LinuxDeb;
    }

    private static string ResolveBinaryPath(CliCommandOptions options, string projectRoot, string projectName)
    {
        if (options.GetValue("binary", "b") is { } explicitBin)
        {
            return Path.GetFullPath(Path.Combine(options.WorkingDirectory, explicitBin));
        }

        var buildBin = Path.Combine(projectRoot, "build", "bin");
        var exeName = OperatingSystem.IsWindows() ? $"{projectName}.exe" : projectName;
        var candidate = Path.Combine(buildBin, exeName);
        if (File.Exists(candidate)) { return candidate; }

        var altCandidate = Path.Combine(buildBin, projectName);
        return File.Exists(altCandidate) ? altCandidate : candidate;
    }
}
