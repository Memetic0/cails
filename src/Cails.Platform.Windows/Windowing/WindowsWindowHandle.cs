using Cails.Platform.Abstractions.Hosting.Types;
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
            DwmInterop.SetImmersiveDarkMode(hwnd, options.Theme == WindowTheme.Dark);
            if (options.EnableFileDrop) { ShellDropInterop.DragAcceptFiles(hwnd, true); }
            if (options.Visible) { User32Interop.ShowWindow(hwnd, 5); }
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
    public void Show()
    {
        _dispatcher.VerifyAccess();
        IsVisible = true;
        if (_hwnd != 0 && OperatingSystem.IsWindows()) { User32Interop.ShowWindow(_hwnd, 5); }
    }

    /// <inheritdoc />
    public void Hide()
    {
        _dispatcher.VerifyAccess();
        IsVisible = false;
        if (_hwnd != 0 && OperatingSystem.IsWindows()) { User32Interop.ShowWindow(_hwnd, 0); }
    }

    /// <inheritdoc />
    public void Focus()
    {
        _dispatcher.VerifyAccess();
        IsVisible = true;
        IsFocused = true;
        FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(true));
    }

    /// <inheritdoc />
    public void Center() => _dispatcher.VerifyAccess();

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        _dispatcher.VerifyAccess();
        Title = title;
        if (_hwnd != 0 && OperatingSystem.IsWindows()) { User32Interop.SetWindowTextW(_hwnd, title); }
    }

    /// <inheritdoc />
    public void SetBounds(WindowBounds bounds)
    {
        _dispatcher.VerifyAccess();
        bounds.Validate();
        Bounds = bounds;
        if (_hwnd != 0 && OperatingSystem.IsWindows())
        {
            User32Interop.SetWindowPos(_hwnd, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0004 | 0x0010);
        }

        Moved?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
        Resized?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
    }

    /// <inheritdoc />
    public void SetState(WindowState state)
    {
        _dispatcher.VerifyAccess();
        State = state;
        StateChanged?.Invoke(this, new WindowStateChangedEventArgs(state));
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop) { _dispatcher.VerifyAccess(); AlwaysOnTop = alwaysOnTop; }

    /// <inheritdoc />
    public void StartDragMove()
    {
        _dispatcher.VerifyAccess();
        if (_hwnd != 0 && OperatingSystem.IsWindows())
        {
            User32Interop.ReleaseCapture();
            User32Interop.SendMessageW(_hwnd, User32Interop.WmNcLButtonDown, (nuint)User32Interop.HtCaption, 0);
        }
    }

    /// <inheritdoc />
    public void Close()
    {
        _dispatcher.VerifyAccess();
        if (_closed) { return; }
        var args = new WindowClosingEventArgs();
        Closing?.Invoke(this, args);
        if (args.Cancel) { return; }

        _closed = true;
        IsVisible = false;
        IsFocused = false;
        if (_hwnd != 0 && OperatingSystem.IsWindows()) { User32Interop.DestroyWindow(_hwnd); _hwnd = 0; }
        Closed?.Invoke(this, EventArgs.Empty);
    }

    internal int HitTestFrameless(Win32Rect windowRect, Win32Point cursorScreen, int borderPx, uint dpi)
        => _frameless ? FramelessHitTester.HitTest(windowRect, cursorScreen, borderPx, dpi, _resizable) : FramelessHitTester.HtClient;

    internal void RaiseFilesDropped(IReadOnlyList<string> paths, double x, double y)
        => FilesDropped?.Invoke(this, new FilesDroppedEventArgs(paths, x, y));

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _dispatcher.InvokeAsync(Close);
}
