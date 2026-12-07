using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Windows.Dispatching;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Interop.Types;
using Cails.Platform.Windows.WebView;

namespace Cails.Platform.Windows.Windowing;

/// <summary>
/// Win32 <c>HWND</c> window hosting a <see cref="WindowsWebViewHandle"/> with DWM theming,
/// frameless hit-testing, and per-monitor DPI scaling.
/// </summary>
public sealed class WindowsWindowHandle : IWindowHandle
{
    private readonly WindowsUiDispatcher _dispatcher;
    private readonly WindowsWebViewHandle _webView;
    private readonly bool _frameless;
    private readonly bool _resizable;
    private nint _hwnd;
    private bool _closed;

    internal WindowsWindowHandle(WindowsUiDispatcher dispatcher, string id, WindowOptions options, nint hwnd)
    {
        _dispatcher = dispatcher;
        _hwnd = hwnd;
        _frameless = options.Frameless;
        _resizable = options.Resizable;
        Id = id;
        Title = options.Title;
        State = options.InitialState;
        IsVisible = options.Visible;
        AlwaysOnTop = options.AlwaysOnTop;
        Bounds = new WindowBounds(options.X ?? 0, options.Y ?? 0, options.Width, options.Height);
        _webView = new WindowsWebViewHandle(dispatcher, id, options.EnableDevTools);

        if (hwnd != 0 && OperatingSystem.IsWindows())
        {
            _webView.InitializeNativeWebView2(hwnd, WindowsWindowNativeOps.ConfigureInitial(hwnd, options));
        }

        if (options.InitialUri is not null) { _webView.Navigate(options.InitialUri); }
    }

    /// <inheritdoc />
    public string Id { get; }
    /// <inheritdoc />
    public string Title { get; private set; }
    /// <inheritdoc />
    public WindowBounds Bounds { get; private set; }
    /// <inheritdoc />
    public WindowState State { get; private set; }
    /// <inheritdoc />
    public bool IsVisible { get; private set; }
    /// <inheritdoc />
    public bool IsFocused { get; private set; }
    /// <inheritdoc />
    public bool AlwaysOnTop { get; private set; }
    /// <inheritdoc />
    public IWebViewHandle WebView => _webView;
    internal nint NativeHandle => _hwnd;
    internal bool IsFrameless => _frameless;

    /// <inheritdoc />
    public event EventHandler<WindowClosingEventArgs>? Closing;
    /// <inheritdoc />
    public event EventHandler? Closed;
    /// <inheritdoc />
    public event EventHandler<WindowBoundsChangedEventArgs>? Moved;
    /// <inheritdoc />
    public event EventHandler<WindowBoundsChangedEventArgs>? Resized;
    /// <inheritdoc />
    public event EventHandler<WindowStateChangedEventArgs>? StateChanged;
    /// <inheritdoc />
    public event EventHandler<WindowFocusChangedEventArgs>? FocusChanged;
    /// <inheritdoc />
    public event EventHandler<FilesDroppedEventArgs>? FilesDropped;

    /// <inheritdoc />
    public void Show() { _dispatcher.VerifyAccess(); IsVisible = true; WindowsWindowNativeOps.SetVisible(_hwnd, true); }

    /// <inheritdoc />
    public void Hide() { _dispatcher.VerifyAccess(); IsVisible = false; WindowsWindowNativeOps.SetVisible(_hwnd, false); }

    /// <inheritdoc />
    public void Focus()
    {
        _dispatcher.VerifyAccess();
        IsVisible = true;
        IsFocused = true;
        WindowsWindowNativeOps.Focus(_hwnd);
        FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(true));
    }

    /// <inheritdoc />
    public void Center()
    {
        _dispatcher.VerifyAccess();
        if (WindowsWindowNativeOps.ComputeCenteredBounds(_hwnd, Bounds) is { } centered) { SetBounds(centered); }
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        _dispatcher.VerifyAccess();
        Title = title;
        WindowsWindowNativeOps.SetTitle(_hwnd, title);
    }

    /// <inheritdoc />
    public void SetBounds(WindowBounds bounds)
    {
        _dispatcher.VerifyAccess();
        bounds.Validate();
        Bounds = bounds;
        WindowsWindowNativeOps.ApplyBounds(_hwnd, bounds);
        Moved?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
        Resized?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
    }

    /// <inheritdoc />
    public void SetState(WindowState state)
    {
        _dispatcher.VerifyAccess();
        State = state;
        WindowsWindowNativeOps.ApplyState(_hwnd, state);
        StateChanged?.Invoke(this, new WindowStateChangedEventArgs(state));
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop) { _dispatcher.VerifyAccess(); AlwaysOnTop = alwaysOnTop; WindowsWindowNativeOps.ApplyAlwaysOnTop(_hwnd, alwaysOnTop); }

    /// <inheritdoc />
    public void StartDragMove() { _dispatcher.VerifyAccess(); WindowsWindowNativeOps.StartDragMove(_hwnd); }

    /// <inheritdoc />
    public void Close()
    {
        _dispatcher.VerifyAccess();
        if (_closed || HandleNativeCloseCancelled()) { return; }
        var hwnd = _hwnd;
        _hwnd = 0;
        WindowsWindowNativeOps.Destroy(hwnd);
        OnNativeDestroyed();
    }

    internal bool HandleNativeCloseCancelled() { var args = new WindowClosingEventArgs(); Closing?.Invoke(this, args); return args.Cancel; }

    internal void OnNativeDestroyed()
    {
        if (_closed) { return; }
        _closed = true;
        IsVisible = false;
        IsFocused = false;
        _webView.Dispose();
        Closed?.Invoke(this, EventArgs.Empty);
    }

    internal void OnNativeResized()
    {
        if (_hwnd != 0 && OperatingSystem.IsWindows() && User32Interop.GetClientRect(_hwnd, out var cr)) { _webView.ResizeNative(cr); }
        if (WindowsWindowNativeOps.TryReadBounds(_hwnd, out var b)) { Bounds = b; Resized?.Invoke(this, new WindowBoundsChangedEventArgs(b)); }
    }

    internal void OnNativeMoved()
    {
        if (WindowsWindowNativeOps.TryReadBounds(_hwnd, out var b)) { Bounds = b; Moved?.Invoke(this, new WindowBoundsChangedEventArgs(b)); }
    }

    internal void OnNativeFocusChanged(bool focused) { IsFocused = focused; FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(focused)); }
    internal int HitTestFrameless(Win32Rect windowRect, Win32Point cursorScreen, int borderPx, uint dpi) => _frameless ? FramelessHitTester.HitTest(windowRect, cursorScreen, borderPx, dpi, _resizable) : FramelessHitTester.HtClient;
    internal void RaiseFilesDropped(IReadOnlyList<string> paths, double x, double y) => FilesDropped?.Invoke(this, new FilesDroppedEventArgs(paths, x, y));

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _dispatcher.InvokeAsync(Close);
}
