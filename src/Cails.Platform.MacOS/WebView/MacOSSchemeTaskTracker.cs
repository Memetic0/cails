namespace Cails.Platform.MacOS.WebView;

/// <summary>
/// Thread-safe active task tracker for macOS <c>WKURLSchemeTask</c> handles, preventing
/// <c>didFinish</c> from ever being invoked after <c>webView:stopURLSchemeTask:</c> cancels a task.
/// </summary>
public sealed class MacOSSchemeTaskTracker
{
    private readonly Lock _lock = new();
    private readonly HashSet<nint> _activeTasks = [];

    /// <summary>Gets the number of currently active in-flight scheme tasks.</summary>
    public int ActiveCount
    {
        get
        {
            lock (_lock) { return _activeTasks.Count; }
        }
    }

    /// <summary>Registers a newly started <c>WKURLSchemeTask</c> pointer.</summary>
    public bool StartTask(nint taskHandle)
    {
        if (taskHandle == 0) { return false; }
        lock (_lock) { return _activeTasks.Add(taskHandle); }
    }

    /// <summary>
    /// Atomically claims completion rights for <paramref name="taskHandle"/>.
    /// Returns <see langword="false"/> if the task was already completed or stopped by WebKit.
    /// </summary>
    public bool TryCompleteTask(nint taskHandle)
    {
        lock (_lock) { return _activeTasks.Remove(taskHandle); }
    }

    /// <summary>Marks <paramref name="taskHandle"/> cancelled from <c>stopURLSchemeTask:</c>.</summary>
    public bool CancelTask(nint taskHandle)
    {
        lock (_lock) { return _activeTasks.Remove(taskHandle); }
    }
}
