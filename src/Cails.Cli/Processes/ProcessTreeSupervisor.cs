using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Cails.Cli.Processes.Types;

namespace Cails.Cli.Processes;

/// <summary>
/// Manages supervised child process trees and installs OS signal handlers (<c>SIGINT</c>/<c>SIGTERM</c>/<c>ProcessExit</c>)
/// so all descendant processes are terminated cleanly on shutdown.
/// </summary>
public sealed class ProcessTreeSupervisor : IAsyncDisposable
{
    private readonly ConcurrentDictionary<int, SupervisedProcessHandle> _handles = new();
    private readonly PosixSignalRegistration? _sigIntReg;
    private readonly PosixSignalRegistration? _sigTermReg;
    private readonly bool _registerOsSignals;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="ProcessTreeSupervisor"/> class.</summary>
    public ProcessTreeSupervisor(bool registerOsSignals = true)
    {
        _registerOsSignals = registerOsSignals;
        if (registerOsSignals)
        {
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            if (!OperatingSystem.IsWindows())
            {
                _sigIntReg = PosixSignalRegistration.Create(PosixSignal.SIGINT, _ => StopAllImmediate());
                _sigTermReg = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => StopAllImmediate());
            }
        }
    }

    /// <summary>Starts a shell command line under supervision.</summary>
    public SupervisedProcessHandle StartShellCommand(
        string label,
        string shellCommand,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null,
        TextWriter? stdout = null,
        TextWriter? stderr = null)
    {
        var (exe, argList) = OperatingSystem.IsWindows()
            ? ("cmd.exe", (IReadOnlyList<string>)["/d", "/s", "/c", shellCommand])
            : ("/bin/sh", (IReadOnlyList<string>)["-c", shellCommand]);

        return Start(new SupervisedProcessOptions
        {
            Label = label,
            FileName = exe,
            ArgumentList = argList,
            WorkingDirectory = workingDirectory,
            EnvironmentVariables = environment,
            StandardOutput = stdout,
            StandardError = stderr,
        });
    }

    /// <summary>Starts a child process under supervision and tracks it until stopped or disposed.</summary>
    public SupervisedProcessHandle Start(SupervisedProcessOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        var psi = new ProcessStartInfo(options.FileName)
        {
            WorkingDirectory = options.WorkingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        if (options.ArgumentList is not null)
        {
            foreach (var arg in options.ArgumentList) { psi.ArgumentList.Add(arg); }
        }
        else if (!string.IsNullOrEmpty(options.Arguments))
        {
            psi.Arguments = options.Arguments;
        }

        if (options.EnvironmentVariables is not null)
        {
            foreach (var (key, value) in options.EnvironmentVariables)
            {
                psi.Environment[key] = value;
            }
        }

        var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to start supervised process '{options.Label}' ({options.FileName}).");

        var handle = new SupervisedProcessHandle(options.Label, process, options.StandardOutput, options.StandardError);
        _handles[handle.ProcessId] = handle;
        return handle;
    }

    /// <summary>Stops and untracks a single supervised process handle.</summary>
    public async ValueTask StopAsync(SupervisedProcessHandle? handle, CancellationToken ct = default)
    {
        if (handle is null) { return; }
        _handles.TryRemove(handle.ProcessId, out _);
        await handle.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Stops every active supervised process tree immediately.</summary>
    public void StopAllImmediate()
    {
        foreach (var kv in _handles.ToArray())
        {
            if (_handles.TryRemove(kv.Key, out var handle))
            {
                handle.StopImmediate();
            }
        }
    }

    /// <summary>Stops and disposes every active supervised process tree.</summary>
    public async ValueTask StopAllAsync(CancellationToken ct = default)
    {
        foreach (var kv in _handles.ToArray())
        {
            if (_handles.TryRemove(kv.Key, out var handle))
            {
                await handle.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (_registerOsSignals)
        {
            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            _sigIntReg?.Dispose();
            _sigTermReg?.Dispose();
        }

        await StopAllAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private void OnProcessExit(object? sender, EventArgs e) => StopAllImmediate();
}
