using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Cails.Cli.Bindings;
using Cails.Cli.Manifest;
using Cails.Cli.Parsing;
using Cails.Cli.Parsing.Types;
using Cails.Cli.Scaffolding;

namespace Cails.Cli.Commands;

/// <summary>
/// Implements <c>cails build</c> orchestrating binding sync, frontend bundling, and self-contained .NET publish.
/// </summary>
public sealed partial class BuildCommand : ICliCommand
{
    [GeneratedRegex("^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeTokenRegex();
    /// <inheritdoc />
    public string Name => "build";

    /// <inheritdoc />
    public string Description => "Build frontend bundle and publish self-contained NativeAOT or SingleFile binary.";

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
        var csprojPath = Path.GetFullPath(Path.Combine(projectRoot, manifest.Backend!.Project));
        var frontendDir = Path.GetFullPath(Path.Combine(projectRoot, manifest.Frontend!.Dir));
        var bindingsOut = Path.GetFullPath(Path.Combine(projectRoot, manifest.Frontend.BindingsOutDir));
        var distDir = Path.GetFullPath(Path.Combine(projectRoot, manifest.Frontend.DistDir));
        ProjectScaffolder.SyncVendoredRuntimeIfPresent(frontendDir);
        RoslynProjectBindingsGenerator.Generate(csprojPath, bindingsOut, ct: ct);

        if (!options.HasFlag("skip-frontend"))
        {
            var nodeModules = Path.Combine(frontendDir, "node_modules");
            if (!Directory.Exists(nodeModules) && !string.IsNullOrWhiteSpace(manifest.Frontend.InstallCommand))
            {
                var installCode = await RunShellCommandAsync(manifest.Frontend.InstallCommand, frontendDir, stdout, stderr, ct).ConfigureAwait(false);
                if (installCode != 0) { return installCode; }
            }

            var buildCode = await RunShellCommandAsync(manifest.Frontend.BuildCommand, frontendDir, stdout, stderr, ct).ConfigureAwait(false);
            if (buildCode != 0) { return buildCode; }
        }

        var outputDir = options.GetValue("output", "o") is { } explicitOut
            ? Path.GetFullPath(Path.Combine(options.WorkingDirectory, explicitOut))
            : Path.GetFullPath(Path.Combine(projectRoot, "build", "bin"));
        Directory.CreateDirectory(outputDir);

        var configuration = options.GetValue("configuration", "c") ?? "Release";
        var rid = options.GetValue("rid", "runtime", "r") ?? ResolveDefaultRid();
        if (!SafeTokenRegex().IsMatch(configuration) || !SafeTokenRegex().IsMatch(rid))
        {
            await stderr.WriteLineAsync($"Invalid configuration ('{configuration}') or RID ('{rid}'). Expected [A-Za-z0-9._-]+.").ConfigureAwait(false);
            return 2;
        }

        var useAot = options.HasFlag("aot") || (!options.HasFlag("no-aot") && manifest.Backend.Aot);
        var publishArgs = BuildPublishArgumentList(csprojPath, configuration, rid, outputDir, useAot, distDir);
        var publishCode = await RunProcessAsync("dotnet", publishArgs, projectRoot, stdout, stderr, ct).ConfigureAwait(false);
        if (publishCode != 0) { return publishCode; }

        if (options.HasFlag("external-assets") && Directory.Exists(distDir))
        {
            CopyDirectory(distDir, Path.Combine(outputDir, "wwwroot"));
        }

        await stdout.WriteLineAsync($"Build complete: '{outputDir}' (rid={rid}, mode={(useAot ? "NativeAOT" : "SingleFile")}).").ConfigureAwait(false);
        return 0;
    }

    /// <summary>Constructs deterministic <c>dotnet publish</c> arguments for SingleFile or NativeAOT builds.</summary>
    public static string BuildPublishArguments(
        string csprojPath, string configuration, string rid, string outputDir, bool useAot, string? assetsDir = null)
    {
        var modeFlags = useAot ? "-p:CailsPublishMode=aot -p:OptimizationPreference=Size" : "-p:CailsPublishMode=singlefile";
        var assetsFlags = !string.IsNullOrWhiteSpace(assetsDir)
            ? $" -p:CailsAutoBuildFrontend=false -p:CailsAssetsDir=\"{assetsDir}\""
            : " -p:CailsAutoBuildFrontend=false";
        var nugetCfg = Environment.GetEnvironmentVariable("CAILS_NUGET_CONFIG");
        var cfgArg = !string.IsNullOrWhiteSpace(nugetCfg) && File.Exists(nugetCfg) ? $" --configfile \"{nugetCfg}\"" : string.Empty;
        return $"publish \"{csprojPath}\" -c {configuration} -r {rid} --self-contained true {modeFlags}{assetsFlags} -o \"{outputDir}\"{cfgArg}";
    }

    /// <summary>Constructs argv-safe <c>dotnet publish</c> arguments for <see cref="ProcessStartInfo.ArgumentList"/>.</summary>
    public static IReadOnlyList<string> BuildPublishArgumentList(
        string csprojPath, string configuration, string rid, string outputDir, bool useAot, string? assetsDir = null)
    {
        var args = new List<string>
        {
            "publish", csprojPath, "-c", configuration, "-r", rid, "--self-contained", "true",
            useAot ? "-p:CailsPublishMode=aot" : "-p:CailsPublishMode=singlefile",
        };
        if (useAot) { args.Add("-p:OptimizationPreference=Size"); }
        args.Add("-p:CailsAutoBuildFrontend=false");
        if (!string.IsNullOrWhiteSpace(assetsDir)) { args.Add($"-p:CailsAssetsDir={assetsDir}"); }
        args.Add("-o");
        args.Add(outputDir);
        var nugetCfg = Environment.GetEnvironmentVariable("CAILS_NUGET_CONFIG");
        if (!string.IsNullOrWhiteSpace(nugetCfg) && File.Exists(nugetCfg))
        {
            args.Add("--configfile");
            args.Add(nugetCfg);
        }

        return args;
    }

    private static string ResolveDefaultRid()
    {
        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        if (OperatingSystem.IsWindows()) { return $"win-{arch}"; }
        if (OperatingSystem.IsMacOS()) { return $"osx-{arch}"; }
        return $"linux-{arch}";
    }

    private static Task<int> RunShellCommandAsync(string command, string workingDir, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var (fileName, args) = OperatingSystem.IsWindows()
            ? ("cmd.exe", (IReadOnlyList<string>)["/d", "/s", "/c", command])
            : ("/bin/sh", (IReadOnlyList<string>)["-c", command]);
        return RunProcessAsync(fileName, args, workingDir, stdout, stderr, ct);
    }

    private static async Task<int> RunProcessAsync(string fileName, IReadOnlyList<string> arguments, string workingDir, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in arguments) { psi.ArgumentList.Add(arg); }

        using var process = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start '{fileName}'.");
        var outTask = process.StandardOutput.ReadToEndAsync(ct);
        var errTask = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct).ConfigureAwait(false);
        var outText = await outTask.ConfigureAwait(false);
        var errText = await errTask.ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(outText)) { await stdout.WriteAsync(outText).ConfigureAwait(false); }
        if (!string.IsNullOrWhiteSpace(errText)) { await stderr.WriteAsync(errText).ConfigureAwait(false); }
        return process.ExitCode;
    }

    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, file);
            var target = Path.Combine(destDir, rel);
            var targetDir = Path.GetDirectoryName(target);
            if (!string.IsNullOrWhiteSpace(targetDir)) { Directory.CreateDirectory(targetDir); }
            File.Copy(file, target, overwrite: true);
        }
    }
}
