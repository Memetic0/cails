using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;
using Cails.Platform.MacOS.WebView;

namespace Cails.Platform.MacOS.Windowing;

/// <summary>
/// macOS AppKit <c>NSWindow</c> hosting a <see cref="MacOSWebViewHandle"/>.
/// </summary>
public sealed unsafe class MacOSWindowHandle : IWindowHandle
{
    private readonly MacOSUiDispatcher _dispatcher;
    private readonly MacOSWebViewHandle _webView;
    private readonly GCHandle _selfHandle;
    private nint _nativeHandle;
    private bool _closed;

    internal MacOSWindowHandle(MacOSUiDispatcher dispatcher, string id, WindowOptions options)
    {
        _dispatcher = dispatcher;
        Id = id;
        Title = options.Title;
        State = options.InitialState;
        IsVisible = options.Visible;
        AlwaysOnTop = options.AlwaysOnTop;
        Bounds = new WindowBounds(options.X ?? 0, options.Y ?? 0, options.Width, options.Height);
        _webView = new MacOSWebViewHandle(dispatcher, id, options.EnableDevTools, options.InitialUri);
        _selfHandle = GCHandle.Alloc(this);

        if (OperatingSystem.IsMacOS())
        {
            _nativeHandle = MacOSWindowInterop.CreateWindow(
                options.Title, options.Width, options.Height,
                options.Resizable ? 1 : 0, options.Frameless ? 1 : 0, options.AlwaysOnTop ? 1 : 0,
                options.Transparent ? 1 : 0, options.EnableDevTools ? 1 : 0,
                &MacOSWindowCallbacks.OnSchemeRequest, &MacOSWindowCallbacks.OnSchemeStop,
                &MacOSWindowCallbacks.OnJsMessage,
                &MacOSWindowCallbacks.OnNavigate, &MacOSWindowCallbacks.OnClosing,
                &MacOSWindowCallbacks.OnClosed, GCHandle.ToIntPtr(_selfHandle));
            _webView.AttachNativeHandle(_nativeHandle);
            if (options.Visible) { MacOSWindowInterop.Show(_nativeHandle); }
        }

        if (options.InitialUri is not null)
        {
            var initialUri = options.InitialUri;
            _dispatcher.Post(() => { if (!_closed) { _webView.Navigate(initialUri); } });
        }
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

    internal MacOSWebViewHandle MacWebView => _webView;
    internal nint NativeHandle => _nativeHandle;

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
    public void Show() { _dispatcher.VerifyAccess(); IsVisible = true; if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.Show(_nativeHandle); } }

    /// <inheritdoc />
    public void Hide() { _dispatcher.VerifyAccess(); IsVisible = false; if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.Hide(_nativeHandle); } }

    /// <inheritdoc />
    public void Focus() { _dispatcher.VerifyAccess(); IsVisible = true; IsFocused = true; if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.Focus(_nativeHandle); } FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(true)); }

    /// <inheritdoc />
    public void Center() { _dispatcher.VerifyAccess(); if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.Center(_nativeHandle); } }

    /// <inheritdoc />
    public void SetTitle(string title) { ArgumentNullException.ThrowIfNull(title); _dispatcher.VerifyAccess(); Title = title; if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.SetTitle(_nativeHandle, title); } }

    /// <inheritdoc />
    public void SetBounds(WindowBounds bounds)
    {
        _dispatcher.VerifyAccess();
        bounds.Validate();
        Bounds = bounds;
        if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.SetBounds(_nativeHandle, bounds.X, bounds.Y, bounds.Width, bounds.Height); }
        Moved?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
        Resized?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
    }

    /// <inheritdoc />
    public void SetState(WindowState state)
    {
        _dispatcher.VerifyAccess();
        State = state;
        if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.SetState(_nativeHandle, (int)state); }
        StateChanged?.Invoke(this, new WindowStateChangedEventArgs(state));
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop) { _dispatcher.VerifyAccess(); AlwaysOnTop = alwaysOnTop; if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.SetAlwaysOnTop(_nativeHandle, alwaysOnTop ? 1 : 0); } }

    /// <inheritdoc />
    public void StartDragMove() { _dispatcher.VerifyAccess(); if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.StartDrag(_nativeHandle); } }

    /// <inheritdoc />
    public void Close()
    {
        _dispatcher.VerifyAccess();
        if (_closed) { return; }
        if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWindowInterop.Close(_nativeHandle); }
        else { CompleteClosed(); }
    }

    internal bool RaiseClosing()
    {
        var args = new WindowClosingEventArgs();
        Closing?.Invoke(this, args);
        return args.Cancel;
    }

    internal void CompleteClosed()
    {
        if (_closed) { return; }
        _closed = true;
        _nativeHandle = 0;
        IsVisible = false;
        IsFocused = false;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    internal void RaiseFilesDropped(IReadOnlyList<string> paths, double x, double y)
        => FilesDropped?.Invoke(this, new FilesDroppedEventArgs(paths, x, y));

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _dispatcher.InvokeAsync(Close);
}
