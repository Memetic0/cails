using System.Diagnostics;
using Cails.Cli.Processes;

namespace Cails.Cli.Dev;

/// <summary>
/// Monitors the running frontend dev server and backend host processes during <c>cails dev</c>,
/// ignoring intentional host restarts during live reload while exiting cleanly when the app window closes or crashes.
/// </summary>
internal sealed class DevSessionMonitor
{
    private readonly Lock _lock = new();
    private SupervisedProcessHandle? _currentHost;
    private TaskCompletionSource<bool> _hostSwapped = CreateSignal();

    public DevSessionMonitor(SupervisedProcessHandle initialHost)
    {
        _currentHost = initialHost;
    }

    public SupervisedProcessHandle? CurrentHost
    {
        get
        {
            lock (_lock) { return _currentHost; }
        }
    }

    public void UpdateHost(SupervisedProcessHandle nextHost)
    {
        TaskCompletionSource<bool> previousSignal;
        lock (_lock)
        {
            _currentHost = nextHost;
            previousSignal = _hostSwapped;
            _hostSwapped = CreateSignal();
        }

        previousSignal.TrySetResult(true);
    }

    public async Task<int> WaitUntilSessionEndsAsync(
        SupervisedProcessHandle frontendHandle,
        TextWriter stderr,
        CancellationToken ct)
    {
        var frontendExitTask = frontendHandle.WaitForExitAsync(ct);

        while (!ct.IsCancellationRequested)
        {
            SupervisedProcessHandle? host;
            Task swapTask;
            lock (_lock)
            {
                host = _currentHost;
                swapTask = _hostSwapped.Task;
            }

            if (host is null)
            {
                var finishedWithoutHost = await Task.WhenAny(frontendExitTask, swapTask).ConfigureAwait(false);
                if (finishedWithoutHost == frontendExitTask)
                {
                    if (ct.IsCancellationRequested || frontendHandle.WasStoppedBySupervisor) { return 0; }
                    var code = frontendHandle.ExitCode ?? 1;
                    await stderr.WriteLineAsync($"Frontend dev server exited unexpectedly (exit code {code}).").ConfigureAwait(false);
                    return code == 0 ? 1 : code;
                }

                continue;
            }

            var hostExitTask = host.WaitForExitAsync(ct);
            var completed = await Task.WhenAny(frontendExitTask, hostExitTask, swapTask).ConfigureAwait(false);

            if (ct.IsCancellationRequested) { return 0; }

            if (completed == frontendExitTask)
            {
                if (frontendHandle.WasStoppedBySupervisor) { return 0; }
                var code = frontendHandle.ExitCode ?? 1;
                await stderr.WriteLineAsync($"Frontend dev server exited unexpectedly (exit code {code}).").ConfigureAwait(false);
                return code == 0 ? 1 : code;
            }

            if (completed == hostExitTask)
            {
                if (host.WasStoppedBySupervisor)
                {
                    // Intentional stop during live reload — wait for the new host handle to be installed.
                    try { await swapTask.WaitAsync(ct).ConfigureAwait(false); }
                    catch (OperationCanceledException) { return 0; }
                    continue;
                }

                var code = host.ExitCode ?? 0;
                if (code != 0)
                {
                    await stderr.WriteLineAsync($"Backend host exited with code {code}.").ConfigureAwait(false);
                }

                return code;
            }
        }

        return 0;
    }

    public static async Task<int> RunShellCommandAsync(
        string command, string workingDir, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var (exe, args) = OperatingSystem.IsWindows()
            ? ("cmd.exe", (IReadOnlyList<string>)["/d", "/s", "/c", command])
            : ("/bin/sh", (IReadOnlyList<string>)["-c", command]);
        var psi = new ProcessStartInfo(exe)
        {
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in args) { psi.ArgumentList.Add(arg); }

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start '{exe}'.");
        var outTask = proc.StandardOutput.ReadToEndAsync(ct);
        var errTask = proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        var outText = await outTask.ConfigureAwait(false);
        var errText = await errTask.ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(outText)) { await stdout.WriteAsync(outText).ConfigureAwait(false); }
        if (!string.IsNullOrWhiteSpace(errText)) { await stderr.WriteAsync(errText).ConfigureAwait(false); }
        return proc.ExitCode;
    }

    private static TaskCompletionSource<bool> CreateSignal()
        => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
