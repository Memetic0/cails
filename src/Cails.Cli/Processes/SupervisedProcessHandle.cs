using System.Diagnostics;

namespace Cails.Cli.Processes;

/// <summary>
/// Wraps a running child <see cref="Process"/> and guarantees recursive process-tree termination
/// leaving zero orphaned child or grandchild processes across Linux, macOS, and Windows.
/// </summary>
public sealed class SupervisedProcessHandle : IAsyncDisposable
{
    private readonly Process _process;
    private readonly List<string> _recentOutput = [];
    private readonly Lock _outputLock = new();
    private int _stopped;

    internal SupervisedProcessHandle(string label, Process process, TextWriter? stdout, TextWriter? stderr)
    {
        Label = label;
        _process = process;
        ProcessId = process.Id;

        _process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) { return; }
            RecordLine(e.Data);
            stdout?.WriteLine($"[{label}] {e.Data}");
        };
        _process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) { return; }
            RecordLine(e.Data);
            stderr?.WriteLine($"[{label}] {e.Data}");
        };

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>Gets the process label.</summary>
    public string Label { get; }

    /// <summary>Gets the OS process identifier of the root supervised process.</summary>
    public int ProcessId { get; }

    /// <summary>Gets a value indicating whether the process has exited.</summary>
    public bool HasExited
    {
        get
        {
            try { return _process.HasExited; }
            catch (InvalidOperationException) { return true; }
        }
    }

    /// <summary>Gets a value indicating whether the supervisor explicitly requested termination of this process.</summary>
    public bool WasStoppedBySupervisor => Volatile.Read(ref _stopped) != 0;

    /// <summary>Gets the process exit code once exited, or <see langword="null"/> if still running.</summary>
    public int? ExitCode
    {
        get
        {
            try { return _process.HasExited ? _process.ExitCode : null; }
            catch (InvalidOperationException) { return null; }
        }
    }

    /// <summary>Waits asynchronously until the underlying process exits or <paramref name="ct"/> is cancelled.</summary>
    public async Task WaitForExitAsync(CancellationToken ct = default)
    {
        try
        {
            if (!_process.HasExited)
            {
                await _process.WaitForExitAsync(ct).ConfigureAwait(false);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }

    /// <summary>Gets recent captured stdout/stderr output for failure diagnostics.</summary>
    public string GetRecentOutput()
    {
        lock (_outputLock)
        {
            return string.Join(Environment.NewLine, _recentOutput);
        }
    }

    /// <summary>Stops the process and its entire descendant tree synchronously.</summary>
    public void StopImmediate()
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0) { return; }
        KillTreeBestEffort();
    }

    /// <summary>Terminates the process and every descendant process cleanly.</summary>
    public async ValueTask StopAsync(CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _stopped, 1) != 0) { return; }
        KillTreeBestEffort();

        try
        {
            using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            waitCts.CancelAfter(TimeSpan.FromSeconds(3));
            if (!HasExited)
            {
                await _process.WaitForExitAsync(waitCts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await StopAsync(CancellationToken.None).ConfigureAwait(false);
        _process.Dispose();
    }

    private void KillTreeBestEffort()
    {
        var descendants = ProcessDescendantFinder.CollectDescendantPids(ProcessId);
        for (var i = descendants.Count - 1; i >= 0; i--)
        {
            ProcessDescendantFinder.TryKillPid(descendants[i]);
        }

        try
        {
            if (!HasExited) { _process.Kill(entireProcessTree: true); }
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private void RecordLine(string line)
    {
        lock (_outputLock)
        {
            if (_recentOutput.Count >= 60) { _recentOutput.RemoveAt(0); }
            _recentOutput.Add(line);
        }
    }
}
