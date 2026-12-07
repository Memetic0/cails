using System.Diagnostics;
using System.Globalization;
using Cails.Cli.Dev.Types;
using Cails.Cli.Manifest;
using Cails.Cli.Processes;
using Cails.Cli.Processes.Types;
using Cails.Cli.Scaffolding;

namespace Cails.Cli.Dev;

/// <summary>
/// Coordinates <c>cails dev</c>: initial C# build + binding sync, optional frontend dependency install,
/// frontend HMR startup + readiness probe, live debounced C# watching, and bounds-preserving host restarts.
/// </summary>
public sealed class DevOrchestrator
{
    private readonly ManifestValidationResult _manifestResult;
    private readonly DevSessionOptions _options;

    /// <summary>Initializes a new instance of the <see cref="DevOrchestrator"/> class.</summary>
    public DevOrchestrator(ManifestValidationResult manifestResult, DevSessionOptions? options = null)
    {
        _manifestResult = manifestResult ?? throw new ArgumentNullException(nameof(manifestResult));
        if (!manifestResult.IsValid || manifestResult.Manifest is null)
        {
            throw new ArgumentException("Manifest must be valid.", nameof(manifestResult));
        }

        _options = options ?? new DevSessionOptions();
    }

    /// <summary>Gets the resolved loopback URI of the running frontend dev server once started.</summary>
    public Uri? ActiveDevServerUri { get; private set; }

    /// <summary>Gets the number of times the C# host has been started (initial launch + live reloads).</summary>
    public int HostLaunchCount { get; private set; }

    /// <summary>Runs the dev workflow until the host exits, the frontend server fails, or <paramref name="ct"/> is cancelled.</summary>
    public async Task<int> RunAsync(TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var manifest = _manifestResult.Manifest!;
        var projectRoot = _manifestResult.ProjectRoot;
        var frontendDir = Path.GetFullPath(Path.Combine(projectRoot, manifest.Frontend!.Dir));
        var csprojPath = Path.GetFullPath(Path.Combine(projectRoot, manifest.Backend!.Project));
        var bindingsOut = Path.GetFullPath(Path.Combine(projectRoot, manifest.Frontend.BindingsOutDir));
        var boundsFile = string.IsNullOrWhiteSpace(_options.WindowBoundsFilePath)
            ? Path.Combine(projectRoot, ".cails", "dev-window-bounds.json")
            : Path.GetFullPath(_options.WindowBoundsFilePath);

        // 1. Sync vendored runtime (if present), build backend, and emit fresh TypeScript bindings BEFORE booting the frontend.
        ProjectScaffolder.SyncVendoredRuntimeIfPresent(frontendDir);
        var compiler = new DevIncrementalCompiler(csprojPath, bindingsOut);
        if (!await compiler.InitialBuildAsync(stdout, stderr, ct).ConfigureAwait(false))
        {
            await stderr.WriteLineAsync("Initial backend build failed.").ConfigureAwait(false);
            return 1;
        }

        // 2. Install frontend dependencies automatically on first run when node_modules is missing.
        var nodeModules = Path.Combine(frontendDir, "node_modules");
        if (!Directory.Exists(nodeModules) && !string.IsNullOrWhiteSpace(manifest.Frontend.InstallCommand))
        {
            await stdout.WriteLineAsync($"Installing frontend dependencies ({manifest.Frontend.InstallCommand}) ...").ConfigureAwait(false);
            var installCode = await DevSessionMonitor.RunShellCommandAsync(manifest.Frontend.InstallCommand, frontendDir, stdout, stderr, ct).ConfigureAwait(false);
            if (installCode != 0)
            {
                await stderr.WriteLineAsync($"Frontend dependency install failed with exit code {installCode}.").ConfigureAwait(false);
                return installCode;
            }
        }

        var port = _options.Port ?? EphemeralPortAllocator.AllocateLoopbackPort();
        var devUri = new Uri($"http://127.0.0.1:{port}");
        ActiveDevServerUri = devUri;
        var devCmd = manifest.Frontend.DevCommand.Replace("{port}", port.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

        await using var supervisor = new ProcessTreeSupervisor(_options.RegisterOsSignals);
        await stdout.WriteLineAsync($"Starting frontend dev server on {devUri} ...").ConfigureAwait(false);
        var frontendHandle = supervisor.StartShellCommand("frontend", devCmd, frontendDir, stdout: stdout, stderr: stderr);

        await DevServerReadinessProbe.WaitUntilReadyAsync(devUri, frontendHandle, _options.ServerReadinessTimeout, ct).ConfigureAwait(false);
        await stdout.WriteLineAsync($"Frontend dev server ready at {devUri}.").ConfigureAwait(false);

        var initialHost = LaunchHost(supervisor, compiler, devUri, boundsFile, stdout, stderr);
        HostLaunchCount++;
        var monitor = new DevSessionMonitor(initialHost);

        using var reloadGate = new SemaphoreSlim(1, 1);
        var projectDir = Path.GetDirectoryName(csprojPath) ?? projectRoot;
        using var watcher = new CSharpSourceWatcher(projectDir, _options.WatchDebounce, projectChanged =>
        {
            _ = HandleSourceChangeAsync(reloadGate, projectChanged, supervisor, compiler, devUri, boundsFile, monitor, stdout, stderr, ct);
        });
        watcher.Start();

        int exitCode;
        try
        {
            exitCode = await monitor.WaitUntilSessionEndsAsync(frontendHandle, stderr, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            exitCode = 0;
        }

        await supervisor.StopAllAsync(CancellationToken.None).ConfigureAwait(false);
        return exitCode;
    }

    private async Task HandleSourceChangeAsync(
        SemaphoreSlim reloadGate, bool projectFileChanged, ProcessTreeSupervisor supervisor, DevIncrementalCompiler compiler,
        Uri devUri, string boundsFile, DevSessionMonitor monitor, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        if (ct.IsCancellationRequested) { return; }

        await reloadGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var sw = Stopwatch.StartNew();
            var (ok, peBytes, pdbBytes) = await compiler.PrepareRebuildAsync(projectFileChanged, stdout, stderr, ct).ConfigureAwait(false);
            if (!ok)
            {
                await stderr.WriteLineAsync("Backend rebuild failed; keeping previous host running.").ConfigureAwait(false);
                return;
            }

            await supervisor.StopAsync(monitor.CurrentHost, ct).ConfigureAwait(false);
            compiler.CommitInProcessArtifacts(peBytes, pdbBytes);
            var restarted = LaunchHost(supervisor, compiler, devUri, boundsFile, stdout, stderr);
            monitor.UpdateHost(restarted);
            HostLaunchCount++;
            sw.Stop();
            await stdout.WriteLineAsync($"Reloaded bindings & restarted backend host in {sw.ElapsedMilliseconds} ms.").ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await stderr.WriteLineAsync($"Live reload error: {ex.Message}").ConfigureAwait(false); }
        finally { reloadGate.Release(); }
    }

    private SupervisedProcessHandle LaunchHost(
        ProcessTreeSupervisor supervisor, DevIncrementalCompiler compiler, Uri devUri, string boundsFile, TextWriter stdout, TextWriter stderr)
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CAILS_DEV_URL"] = devUri.ToString().TrimEnd('/'),
            ["CAILS_DEV_BOUNDS_FILE"] = boundsFile,
        };
        if (_options.ExtraHostEnvironment is not null)
        {
            foreach (var (k, v) in _options.ExtraHostEnvironment) { env[k] = v; }
        }

        return supervisor.Start(new SupervisedProcessOptions
        {
            Label = "backend",
            FileName = "dotnet",
            ArgumentList = [compiler.OutputAssemblyPath],
            WorkingDirectory = compiler.OutputDirectory,
            EnvironmentVariables = env,
            StandardOutput = stdout,
            StandardError = stderr,
        });
    }
}
