using System.Collections.Concurrent;
using Cails.Core.Security.Types;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Windowing;

/// <summary>Thread-safe <see cref="IWindowManager"/> coordinating UI-thread marshaling and quit-on-last-window policy.</summary>
public sealed class WindowManager : IWindowManager
{
    private readonly IPlatformHost _platform;
    private readonly bool _quitOnLastWindowClosed;
    private readonly string? _devBoundsFilePath;
    private readonly CailsSecurityOptions? _securityOptions;
    private readonly ConcurrentDictionary<string, IWindowHandle> _windows = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, WindowEventSubscription> _subscriptions = new(StringComparer.Ordinal);
    private readonly Lock _stateLock = new();
    private int _nextId;
    private IWindowHandle? _main;
    private IWindowHandle? _focused;
    private WindowBounds? _lastMainBounds;
    private bool _hasEverCreatedWindow;
    private bool _isShuttingDown;

    internal WindowManager(IPlatformHost platform, bool quitOnLastWindowClosed, string? devBoundsFilePath = null, CailsSecurityOptions? securityOptions = null)
    {
        _platform = platform ?? throw new ArgumentNullException(nameof(platform));
        _quitOnLastWindowClosed = quitOnLastWindowClosed; _devBoundsFilePath = devBoundsFilePath; _securityOptions = securityOptions;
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
        lock (_stateLock) { _main = window; _lastMainBounds = window.Bounds; }
        return window;
    }

    /// <inheritdoc />
    public async ValueTask<IWindowHandle> CreateAsync(WindowOptions options, string? windowId = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if (_securityOptions is not null) { options = options with { EnableDevTools = _securityOptions.EnableDevTools }; }

        var id = string.IsNullOrWhiteSpace(windowId) ? $"w{Interlocked.Increment(ref _nextId)}" : windowId;
        if (_windows.ContainsKey(id)) { throw new InvalidOperationException($"A window with identifier '{id}' already exists."); }

        WindowBounds? restoredBounds = null;
        if (Main is null && DevWindowBoundsStore.TryLoad(_devBoundsFilePath, out var saved))
        {
            restoredBounds = saved;
            options = options with { X = saved.X, Y = saved.Y, Width = saved.Width, Height = saved.Height };
        }

        return await _platform.Dispatcher.InvokeAsync(() =>
        {
            var created = _platform.CreateWindow(id, options);
            if (!_windows.TryAdd(id, created))
            {
                created.Close();
                throw new InvalidOperationException($"A window with identifier '{id}' already exists.");
            }

            if (restoredBounds is { } target && created.Bounds != target) { created.SetBounds(target); }

            lock (_stateLock)
            {
                _hasEverCreatedWindow = true;
                if (_main is null) { _main = created; _lastMainBounds = created.Bounds; }
                if (created.IsFocused) { _focused = created; }
            }

            _subscriptions[id] = new WindowEventSubscription(
                created, OnWindowFocusChanged, PersistMainBoundsAsync, PersistMainBoundsOnClosing, OnWindowClosed);

            WindowCreated?.Invoke(this, created);
            return created;
        }, ct).ConfigureAwait(false);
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
        WindowBounds? finalBounds = null;
        lock (_stateLock) { _isShuttingDown = true; finalBounds = _lastMainBounds; }

        if (Main is { } mainWindow)
        {
            try
            {
                finalBounds = _platform.Dispatcher.CheckAccess()
                    ? mainWindow.Bounds
                    : await _platform.Dispatcher.InvokeAsync(() => mainWindow.Bounds, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException or OperationCanceledException) { }
        }

        if (finalBounds is { } b) { DevWindowBoundsStore.Save(_devBoundsFilePath, b); }
        DevWindowBoundsStore.Flush();
        foreach (var window in All) { await _platform.Dispatcher.InvokeAsync(window.Close, ct).ConfigureAwait(false); }
    }

    private void PersistMainBoundsAsync(IWindowHandle window, WindowBounds bounds)
    {
        if (!ReferenceEquals(Main, window)) { return; }
        lock (_stateLock) { _lastMainBounds = bounds; }
        DevWindowBoundsStore.ScheduleSave(_devBoundsFilePath, bounds);
    }

    private void PersistMainBoundsOnClosing(IWindowHandle window) => PersistMainBoundsAsync(window, window.Bounds);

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
        if (_subscriptions.TryRemove(window.Id, out var sub)) { sub.Dispose(); }

        bool shouldShutdown;
        lock (_stateLock)
        {
            if (ReferenceEquals(_focused, window)) { _focused = null; }
            if (ReferenceEquals(_main, window)) { _main = _windows.Values.FirstOrDefault(); }

            shouldShutdown = !_isShuttingDown && _hasEverCreatedWindow && _windows.IsEmpty
                && _quitOnLastWindowClosed && !KeepAlive && !_platform.Tray.HasActiveIcon;
        }

        WindowClosed?.Invoke(this, window);
        if (shouldShutdown) { _platform.RequestShutdown(0); }
    }
}
