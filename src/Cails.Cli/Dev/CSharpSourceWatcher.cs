namespace Cails.Cli.Dev;

/// <summary>
/// Debounced <see cref="FileSystemWatcher"/> monitoring backend <c>*.cs</c> and <c>*.csproj</c> files
/// while filtering out build artifacts, frontend directories, and generated <c>*.g.cs</c> outputs.
/// </summary>
public sealed class CSharpSourceWatcher : IDisposable
{
    private readonly string _watchRoot;
    private readonly TimeSpan _debounce;
    private readonly Action<bool> _onBatchReady;
    private readonly FileSystemWatcher _watcher;
    private readonly Lock _lock = new();
    private CancellationTokenSource? _pendingDebounce;
    private bool _pendingProjectFileChanged;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="CSharpSourceWatcher"/> class.</summary>
    public CSharpSourceWatcher(string watchRoot, TimeSpan debounce, Action<bool> onBatchReady)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(watchRoot);
        _watchRoot = Path.GetFullPath(watchRoot);
        _debounce = debounce <= TimeSpan.Zero ? TimeSpan.FromMilliseconds(50) : debounce;
        _onBatchReady = onBatchReady ?? throw new ArgumentNullException(nameof(onBatchReady));

        _watcher = new FileSystemWatcher(_watchRoot)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
            EnableRaisingEvents = false,
        };

        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Deleted += OnFileEvent;
        _watcher.Renamed += OnRenamedEvent;
    }

    /// <summary>Begins raising debounced source change notifications.</summary>
    public void Start() => _watcher.EnableRaisingEvents = true;

    /// <summary>Determines whether <paramref name="fullPath"/> is a relevant C# source or project file.</summary>
    public static bool IsRelevantPath(string watchRoot, string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) { return false; }

        var isCs = fullPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
        var isCsproj = fullPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
        if (!isCs && !isCsproj) { return false; }
        if (fullPath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)) { return false; }

        var rel = Path.GetRelativePath(watchRoot, fullPath);
        foreach (var seg in rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (string.Equals(seg, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "obj", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "frontend", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "node_modules", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, ".git", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, ".cails", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "build", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "artifacts", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e) => HandlePath(e.FullPath);

    private void OnRenamedEvent(object sender, RenamedEventArgs e)
    {
        HandlePath(e.OldFullPath);
        HandlePath(e.FullPath);
    }

    private void HandlePath(string fullPath)
    {
        if (!IsRelevantPath(_watchRoot, fullPath))
        {
            return;
        }

        var isProjectFile = fullPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
        CancellationTokenSource cts;
        lock (_lock)
        {
            if (_disposed) { return; }
            _pendingProjectFileChanged |= isProjectFile;
            _pendingDebounce?.Cancel();
            _pendingDebounce?.Dispose();
            cts = new CancellationTokenSource();
            _pendingDebounce = cts;
        }

        _ = TriggerAfterDebounceAsync(cts);
    }

    private async Task TriggerAfterDebounceAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(_debounce, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        bool projectChanged;
        lock (_lock)
        {
            if (_disposed || !ReferenceEquals(_pendingDebounce, cts))
            {
                return;
            }

            projectChanged = _pendingProjectFileChanged;
            _pendingProjectFileChanged = false;
        }

        _onBatchReady(projectChanged);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) { return; }
            _disposed = true;
            _pendingDebounce?.Cancel();
            _pendingDebounce?.Dispose();
            _pendingDebounce = null;
        }

        _watcher.EnableRaisingEvents = false;
        _watcher.Changed -= OnFileEvent;
        _watcher.Created -= OnFileEvent;
        _watcher.Deleted -= OnFileEvent;
        _watcher.Renamed -= OnRenamedEvent;
        _watcher.Dispose();
    }
}
