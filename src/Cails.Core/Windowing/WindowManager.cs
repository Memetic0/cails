using System.Collections.Concurrent;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Windowing;

/// <summary>
/// Thread-safe implementation of <see cref="IWindowManager"/> coordinating UI-thread marshaling
/// and the quit-on-last-window-closed shutdown policy.
/// </summary>
public sealed class WindowManager : IWindowManager
{
    private readonly IPlatformHost _platform;
    private readonly bool _quitOnLastWindowClosed;
    private readonly ConcurrentDictionary<string, IWindowHandle> _windows = new(StringComparer.Ordinal);
    private readonly Lock _stateLock = new();
    private int _nextId;
    private IWindowHandle? _main;
    private IWindowHandle? _focused;
    private bool _hasEverCreatedWindow;
    private bool _isShuttingDown;

    internal WindowManager(IPlatformHost platform, bool quitOnLastWindowClosed)
    {
        _platform = platform ?? throw new ArgumentNullException(nameof(platform));
        _quitOnLastWindowClosed = quitOnLastWindowClosed;
    }

    /// <inheritdoc />
    public IReadOnlyList<IWindowHandle> All => _windows.Values.ToArray();

    /// <inheritdoc />
    public int Count => _windows.Count;

    /// <inheritdoc />
    public IWindowHandle? Main { get { lock (_stateLock) { return _main; } } }

    /// <inheritdoc />
    public IWindowHandle? Focused { get { lock (_stateLock) { return _focused; } } }

    /// <inheritdoc />
    public bool KeepAlive { get; set; }

    /// <inheritdoc />
    public event EventHandler<IWindowHandle>? WindowCreated;

    /// <inheritdoc />
    public event EventHandler<IWindowHandle>? WindowClosed;

    /// <inheritdoc />
    public bool TryGet(string windowId, out IWindowHandle? window)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);
        return _windows.TryGetValue(windowId, out window);
    }

    /// <inheritdoc />
    public async ValueTask<IWindowHandle> CreateMainAsync(WindowOptions options, string? windowId = null, CancellationToken ct = default)
    {
        var window = await CreateAsync(options, windowId, ct).ConfigureAwait(false);
        lock (_stateLock) { _main = window; }
        return window;
    }

    /// <inheritdoc />
    public async ValueTask<IWindowHandle> CreateAsync(WindowOptions options, string? windowId = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        var id = string.IsNullOrWhiteSpace(windowId) ? $"w{Interlocked.Increment(ref _nextId)}" : windowId;
        if (_windows.ContainsKey(id))
        {
            throw new InvalidOperationException($"A window with identifier '{id}' already exists.");
        }

        var handle = await _platform.Dispatcher.InvokeAsync(() =>
        {
            var created = _platform.CreateWindow(id, options);
            if (!_windows.TryAdd(id, created))
            {
                created.Close();
                throw new InvalidOperationException($"A window with identifier '{id}' already exists.");
            }

            lock (_stateLock)
            {
                _hasEverCreatedWindow = true;
                _main ??= created;
                if (created.IsFocused) { _focused = created; }
            }

            created.FocusChanged += (_, e) => OnWindowFocusChanged(created, e.IsFocused);
            created.Closed += (_, _) => OnWindowClosed(created);

            WindowCreated?.Invoke(this, created);
            return created;
        }, ct).ConfigureAwait(false);

        return handle;
    }

    /// <inheritdoc />
    public async ValueTask CloseAsync(string windowId, CancellationToken ct = default)
    {
        if (_windows.TryGetValue(windowId, out var handle))
        {
            await _platform.Dispatcher.InvokeAsync(handle.Close, ct).ConfigureAwait(false);
        }
    }

    internal async ValueTask CloseAllAsync(CancellationToken ct = default)
    {
        lock (_stateLock) { _isShuttingDown = true; }
        foreach (var window in All)
        {
            await _platform.Dispatcher.InvokeAsync(window.Close, ct).ConfigureAwait(false);
        }
    }

    private void OnWindowFocusChanged(IWindowHandle window, bool isFocused)
    {
        lock (_stateLock)
        {
            if (isFocused) { _focused = window; }
            else if (ReferenceEquals(_focused, window)) { _focused = null; }
        }
    }

    private void OnWindowClosed(IWindowHandle window)
    {
        _windows.TryRemove(window.Id, out _);

        bool shouldShutdown;
        lock (_stateLock)
        {
            if (ReferenceEquals(_focused, window)) { _focused = null; }
            if (ReferenceEquals(_main, window)) { _main = _windows.Values.FirstOrDefault(); }

            shouldShutdown = !_isShuttingDown
                && _hasEverCreatedWindow
                && _windows.IsEmpty
                && _quitOnLastWindowClosed
                && !KeepAlive
                && !_platform.Tray.HasActiveIcon;
        }

        WindowClosed?.Invoke(this, window);
        if (shouldShutdown)
        {
            _platform.RequestShutdown(0);
        }
    }
}
