using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;
using Cails.Platform.Linux.WebView;

namespace Cails.Platform.Linux.Windowing;

/// <summary>GTK 3 top-level window hosting a <see cref="LinuxWebViewHandle"/>.</summary>
public sealed unsafe class LinuxWindowHandle : IWindowHandle
{
    private readonly LinuxUiDispatcher _dispatcher;
    private readonly LinuxWebViewHandle _webView;
    private readonly GCHandle _selfHandle;
    private nint _nativeHandle;
    private bool _closed;

    internal LinuxWindowHandle(LinuxUiDispatcher dispatcher, nint wkContext, string id, WindowOptions options)
    {
        _dispatcher = dispatcher;
        Id = id;
        Title = options.Title;
        State = options.InitialState;
        IsVisible = options.Visible;
        AlwaysOnTop = options.AlwaysOnTop;
        Bounds = new WindowBounds(options.X ?? 0, options.Y ?? 0, options.Width, options.Height);
        _webView = new LinuxWebViewHandle(dispatcher, id, options.EnableDevTools, options.InitialUri);
        _selfHandle = GCHandle.Alloc(this);

        _nativeHandle = LinuxGtkInterop.CreateWindow(
            wkContext, options.Title, options.Width, options.Height,
            options.MinWidth ?? 0, options.MinHeight ?? 0, options.MaxWidth ?? 0, options.MaxHeight ?? 0,
            options.Resizable ? 1 : 0, options.Frameless ? 1 : 0, options.AlwaysOnTop ? 1 : 0, options.EnableDevTools ? 1 : 0,
            &LinuxWindowCallbacks.OnJsMessage, &LinuxWindowCallbacks.OnNavigate,
            &LinuxWindowCallbacks.OnClosing, &LinuxWindowCallbacks.OnClosed, GCHandle.ToIntPtr(_selfHandle));

        NativeWebView = LinuxWebKitInterop.GetWindowWebView(_nativeHandle);
        LinuxGtkInterop.SetWindowEventCallback(_nativeHandle, &LinuxWindowCallbacks.OnWindowEvent);
        _webView.AttachNativeHandle(_nativeHandle);
        if (options.EnableFileDrop) { LinuxDesktopInterop.EnableFileDrop(_nativeHandle, &LinuxWindowCallbacks.OnFileDrop, GCHandle.ToIntPtr(_selfHandle)); }

        if (options.Visible) { LinuxGtkInterop.Show(_nativeHandle); }
        if (options.InitialUri is { } initialUri) { _dispatcher.Post(() => { if (!_closed) { _webView.Navigate(initialUri); } }); }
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

    internal LinuxWebViewHandle LinuxWebView => _webView;
    internal nint NativeHandle => _nativeHandle;
    internal nint NativeWebView { get; private set; }

    internal void SimulateNativeFileDrop(string uriList, double x, double y)
    {
        _dispatcher.VerifyAccess();
        if (_nativeHandle != 0) { LinuxDesktopInterop.SimulateUriDrop(_nativeHandle, uriList, x, y); }
    }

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
    public void Show() { _dispatcher.VerifyAccess(); IsVisible = true; LinuxGtkInterop.Show(_nativeHandle); }

    /// <inheritdoc />
    public void Hide() { _dispatcher.VerifyAccess(); IsVisible = false; LinuxGtkInterop.Hide(_nativeHandle); }

    /// <inheritdoc />
    public void Focus() { _dispatcher.VerifyAccess(); IsVisible = true; IsFocused = true; LinuxGtkInterop.Focus(_nativeHandle); FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(true)); }

    /// <inheritdoc />
    public void Center() { _dispatcher.VerifyAccess(); LinuxGtkInterop.Center(_nativeHandle); }

    /// <inheritdoc />
    public void SetTitle(string title) { ArgumentNullException.ThrowIfNull(title); _dispatcher.VerifyAccess(); Title = title; LinuxGtkInterop.SetTitle(_nativeHandle, title); }

    /// <inheritdoc />
    public void SetBounds(WindowBounds bounds)
    {
        _dispatcher.VerifyAccess();
        bounds.Validate();
        Bounds = bounds;
        LinuxGtkInterop.SetBounds(_nativeHandle, bounds.X, bounds.Y, bounds.Width, bounds.Height);
        Moved?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
        Resized?.Invoke(this, new WindowBoundsChangedEventArgs(bounds));
    }

    /// <inheritdoc />
    public void SetState(WindowState state)
    {
        _dispatcher.VerifyAccess();
        State = state;
        LinuxGtkInterop.SetState(_nativeHandle, (int)state);
        StateChanged?.Invoke(this, new WindowStateChangedEventArgs(state));
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop) { _dispatcher.VerifyAccess(); AlwaysOnTop = alwaysOnTop; LinuxGtkInterop.SetKeepAbove(_nativeHandle, alwaysOnTop ? 1 : 0); }

    /// <inheritdoc />
    public void StartDragMove() { _dispatcher.VerifyAccess(); LinuxGtkInterop.BeginMoveDrag(_nativeHandle); }

    /// <inheritdoc />
    public void Close()
    {
        _dispatcher.VerifyAccess();
        if (_closed || RaiseClosing()) { return; }
        LinuxGtkInterop.Close(_nativeHandle);
    }

    internal bool RaiseClosing()
    {
        var args = new WindowClosingEventArgs();
        Closing?.Invoke(this, args);
        return args.Cancel;
    }

    internal void HandleNativeWindowEvent(int kind, int a, int b, int c, int d)
    {
        if (kind == 1 && c > 0 && d > 0)
        {
            var prev = Bounds;
            var next = new WindowBounds(a, b, c, d);
            Bounds = next;
            if (prev.X != next.X || prev.Y != next.Y) { Moved?.Invoke(this, new WindowBoundsChangedEventArgs(next)); }
            if (prev.Width != next.Width || prev.Height != next.Height) { Resized?.Invoke(this, new WindowBoundsChangedEventArgs(next)); }
        }
        else if (kind == 2 && IsFocused != (a != 0)) { IsFocused = a != 0; FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(IsFocused)); }
        else if (kind == 3 && State != (WindowState)a) { State = (WindowState)a; StateChanged?.Invoke(this, new WindowStateChangedEventArgs(State)); }
    }

    internal void CompleteClosed()
    {
        if (_closed) { return; }
        _closed = true; _nativeHandle = 0; NativeWebView = 0; IsVisible = false; IsFocused = false;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    internal void RaiseFilesDropped(IReadOnlyList<string> paths, double x, double y)
        => FilesDropped?.Invoke(this, new FilesDroppedEventArgs(paths, x, y));

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _dispatcher.InvokeAsync(Close);
}
