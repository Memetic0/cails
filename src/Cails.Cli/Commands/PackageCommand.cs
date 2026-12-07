using System.Runtime.InteropServices;
using Cails.Cli.Manifest;
using Cails.Cli.Packaging;
using Cails.Cli.Packaging.Types;
using Cails.Cli.Parsing;
using Cails.Cli.Parsing.Types;
using Cails.Cli.Scaffolding;

namespace Cails.Cli.Commands;

/// <summary>
/// Implements <c>cails package</c> creating OS-native bundles and installers (<c>.deb</c>, <c>.AppDir</c>/<c>.AppImage</c>, <c>.app</c>, <c>.dmg</c>, Windows NSIS/MSIX/portable)
/// with properly ordered code-signing hooks.
/// </summary>
public sealed class PackageCommand : ICliCommand
{
    /// <inheritdoc />
    public string Name => "package";

    /// <inheritdoc />
    public string Description => "Create OS distribution packages (.deb, AppImage, .app, .dmg, Windows NSIS/MSIX/portable) and run signing hooks.";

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

        var rawFormat = options.GetValue("format", "f");
        if (!TryParseFormat(rawFormat, out var format))
        {
            await stderr.WriteLineAsync($"Unknown package format '{rawFormat}'. Expected: auto, deb, appimage, app, dmg, exe, nsis, msix.").ConfigureAwait(false);
            return 2;
        }

        var manifest = loaded.Manifest;
        var projectRoot = loaded.ProjectRoot;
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
        var version = options.GetValue("version") ?? (string.IsNullOrWhiteSpace(manifest.Version) ? "0.3.0" : manifest.Version);
        var description = options.GetValue("description") ?? $"{manifest.Name} desktop application powered by Cails";
        var pkgOptions = new PackageBuildOptions(
            manifest.Name, TemplateTokenSubstitutor.ToPackageSlug(manifest.Name),
            manifest.Identifier, version, description, binaryPath, outDir, resolvedFormat, arch, options.GetValue("icon"));

        try
        {
            return await ExecutePackageAndSignAsync(pkgOptions, options.HasFlag("sign") || options.HasFlag("dry-run-sign"), options.HasFlag("dry-run-sign"), stdout, stderr, ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            await stderr.WriteLineAsync(ex.Message).ConfigureAwait(false);
            return 1;
        }
    }

    private static async Task<int> ExecutePackageAndSignAsync(
        PackageBuildOptions pkgOptions, bool shouldSign, bool dryRunSign, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        if (pkgOptions.Format is PackageFormat.MacApp or PackageFormat.MacDmg)
        {
            var (appBundle, entitlements) = MacAppBundlePackager.StageAppBundle(pkgOptions);
            if (shouldSign)
            {
                var rc = await RunSigningStepAsync(appBundle, PackageFormat.MacApp, dryRunSign, entitlements, stdout, stderr, ct).ConfigureAwait(false);
                if (rc != 0) { return rc; }
            }

            var artifact = pkgOptions.Format == PackageFormat.MacDmg ? MacAppBundlePackager.CreateDmg(pkgOptions, appBundle) : appBundle;
            await stdout.WriteLineAsync($"Packaged {pkgOptions.Format}: '{artifact}'").ConfigureAwait(false);
            return shouldSign && pkgOptions.Format == PackageFormat.MacDmg && artifact.EndsWith(".dmg", StringComparison.OrdinalIgnoreCase)
                ? await RunSigningStepAsync(artifact, PackageFormat.MacDmg, dryRunSign, null, stdout, stderr, ct).ConfigureAwait(false)
                : 0;
        }

        if (pkgOptions.Format is PackageFormat.WindowsPortable or PackageFormat.WindowsNsis or PackageFormat.WindowsMsix)
        {
            var (stageDir, stagedExe) = pkgOptions.Format == PackageFormat.WindowsMsix
                ? WindowsMsixPackager.StageLayout(pkgOptions)
                : WindowsPackager.StagePortable(pkgOptions);
            if (shouldSign)
            {
                var rc = await RunSigningStepAsync(stagedExe, PackageFormat.WindowsPortable, dryRunSign, null, stdout, stderr, ct).ConfigureAwait(false);
                if (rc != 0) { return rc; }
            }

            var artifact = pkgOptions.Format switch
            {
                PackageFormat.WindowsNsis => WindowsPackager.BuildNsisInstaller(pkgOptions, stagedExe),
                PackageFormat.WindowsMsix => WindowsMsixPackager.PackMsix(pkgOptions, stageDir),
                _ => stageDir,
            };
            await stdout.WriteLineAsync($"Packaged {pkgOptions.Format}: '{artifact}'").ConfigureAwait(false);
            if (shouldSign && pkgOptions.Format == PackageFormat.WindowsNsis)
            {
                if (artifact.EndsWith(".nsi", StringComparison.OrdinalIgnoreCase))
                {
                    await stderr.WriteLineAsync("Cannot sign uncompiled NSIS script; install 'makensis' to compile the installer executable.").ConfigureAwait(false);
                    return 1;
                }

                return await RunSigningStepAsync(artifact, PackageFormat.WindowsNsis, dryRunSign, null, stdout, stderr, ct).ConfigureAwait(false);
            }

            return shouldSign && pkgOptions.Format == PackageFormat.WindowsMsix && artifact.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)
                ? await RunSigningStepAsync(artifact, PackageFormat.WindowsMsix, dryRunSign, null, stdout, stderr, ct).ConfigureAwait(false)
                : 0;
        }

        var linuxArtifact = LinuxPackager.Package(pkgOptions);
        await stdout.WriteLineAsync($"Packaged {pkgOptions.Format}: '{linuxArtifact}'").ConfigureAwait(false);
        return 0;
    }

    private static async Task<int> RunSigningStepAsync(
        string artifactPath, PackageFormat format, bool dryRun, string? entitlementsPath,
        TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var signResult = await SigningHookRunner.ExecuteAsync(artifactPath, format, dryRun: dryRun, ct: ct, entitlementsPath: entitlementsPath).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(signResult.RedactedOutput)) { await stdout.WriteLineAsync(signResult.RedactedOutput.TrimEnd()).ConfigureAwait(false); }
        if (signResult.Succeeded) { return 0; }
        await stderr.WriteLineAsync($"Signing hook failed with exit code {signResult.ExitCode}.").ConfigureAwait(false);
        return signResult.ExitCode;
    }

    private static bool TryParseFormat(string? raw, out PackageFormat format)
    {
        switch (raw?.ToLowerInvariant())
        {
            case null or "" or "auto": format = PackageFormat.Auto; return true;
            case "exe" or "portable" or "win-portable": format = PackageFormat.WindowsPortable; return true;
            case "nsis" or "win-nsis": format = PackageFormat.WindowsNsis; return true;
            case "msix" or "win-msix": format = PackageFormat.WindowsMsix; return true;
            case "app" or "mac-app": format = PackageFormat.MacApp; return true;
            case "dmg" or "mac-dmg": format = PackageFormat.MacDmg; return true;
            case "deb" or "linux-deb": format = PackageFormat.LinuxDeb; return true;
            case "appimage" or "appdir" or "linux-appimage": format = PackageFormat.LinuxAppImage; return true;
            default: format = PackageFormat.Auto; return false;
        }
    }

    private static PackageFormat ResolveHostFormat()
        => OperatingSystem.IsWindows() ? PackageFormat.WindowsNsis : OperatingSystem.IsMacOS() ? PackageFormat.MacApp : PackageFormat.LinuxDeb;

    private static string ResolveBinaryPath(CliCommandOptions options, string projectRoot, string projectName)
    {
        if (options.GetValue("binary", "b") is { } explicitBin) { return Path.GetFullPath(Path.Combine(options.WorkingDirectory, explicitBin)); }
        var buildBin = Path.Combine(projectRoot, "build", "bin");
        var candidate = Path.Combine(buildBin, OperatingSystem.IsWindows() ? $"{projectName}.exe" : projectName);
        if (File.Exists(candidate)) { return candidate; }
        var alt = Path.Combine(buildBin, projectName);
        return File.Exists(alt) ? alt : candidate;
    }
}
