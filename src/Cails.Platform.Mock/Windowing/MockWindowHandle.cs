using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Dispatching;
using Cails.Platform.Mock.WebView;

namespace Cails.Platform.Mock.Windowing;

/// <summary>
/// Headless in-memory implementation of <see cref="IWindowHandle"/> enforcing UI-thread affinity.
/// </summary>
public sealed class MockWindowHandle : IWindowHandle
{
    private readonly MockUiDispatcher _dispatcher;
    private readonly IScreenService _screens;
    private readonly MockWebViewHandle _webView;
    private bool _closed;

    internal MockWindowHandle(MockUiDispatcher dispatcher, IScreenService screens, string id, WindowOptions options)
    {
        _dispatcher = dispatcher;
        _screens = screens;
        Id = id;
        Title = options.Title;
        Bounds = new WindowBounds(options.X ?? 100, options.Y ?? 100, options.Width, options.Height).Validate();
        State = options.InitialState;
        IsVisible = options.Visible;
        IsFocused = options.Visible;
        AlwaysOnTop = options.AlwaysOnTop;
        _webView = new MockWebViewHandle(dispatcher, id, options.EnableDevTools, options.InitialUri);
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

    /// <summary>Gets the concrete <see cref="MockWebViewHandle"/> for test assertions and simulations.</summary>
    public MockWebViewHandle MockWebView => _webView;

    /// <summary>Gets the number of times <see cref="StartDragMove"/> has been called.</summary>
    public int DragMoveCount { get; private set; }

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
    public void Show() { _dispatcher.VerifyAccess(); IsVisible = true; }

    /// <inheritdoc />
    public void Hide()
    {
        _dispatcher.VerifyAccess();
        IsVisible = false;
        if (IsFocused) { IsFocused = false; FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(false)); }
    }

    /// <inheritdoc />
    public void Focus()
    {
        _dispatcher.VerifyAccess();
        IsVisible = true;
        if (!IsFocused) { IsFocused = true; FocusChanged?.Invoke(this, new WindowFocusChangedEventArgs(true)); }
    }

    /// <inheritdoc />
    public void Center()
    {
        _dispatcher.VerifyAccess();
        var work = _screens.GetPrimary().WorkArea;
        var x = work.X + Math.Max(0, (work.Width - Bounds.Width) / 2);
        var y = work.Y + Math.Max(0, (work.Height - Bounds.Height) / 2);
        SetBounds(Bounds with { X = x, Y = y });
    }

    /// <inheritdoc />
    public void SetTitle(string title) { ArgumentNullException.ThrowIfNull(title); _dispatcher.VerifyAccess(); Title = title; }

    /// <inheritdoc />
    public void SetBounds(WindowBounds bounds)
    {
        _dispatcher.VerifyAccess();
        bounds.Validate();
        var previous = Bounds;
        Bounds = bounds;
        if (previous.X != bounds.X || previous.Y != bounds.Y) { Moved?.Invoke(this, new WindowBoundsChangedEventArgs(bounds)); }
        if (previous.Width != bounds.Width || previous.Height != bounds.Height) { Resized?.Invoke(this, new WindowBoundsChangedEventArgs(bounds)); }
    }

    /// <inheritdoc />
    public void SetState(WindowState state)
    {
        _dispatcher.VerifyAccess();
        if (State != state) { State = state; StateChanged?.Invoke(this, new WindowStateChangedEventArgs(state)); }
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop) { _dispatcher.VerifyAccess(); AlwaysOnTop = alwaysOnTop; }

    /// <inheritdoc />
    public void StartDragMove() { _dispatcher.VerifyAccess(); DragMoveCount++; }

    /// <inheritdoc />
    public void Close()
    {
        _dispatcher.VerifyAccess();
        if (_closed) { return; }

        var closingArgs = new WindowClosingEventArgs();
        Closing?.Invoke(this, closingArgs);
        if (closingArgs.Cancel) { return; }

        _closed = true;
        IsVisible = false;
        IsFocused = false;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Simulates OS file drag-and-drop onto this window.</summary>
    public ValueTask SimulateFileDropAsync(IReadOnlyList<string> paths, double x, double y, CancellationToken ct = default)
        => _dispatcher.InvokeAsync(() => FilesDropped?.Invoke(this, new FilesDroppedEventArgs(paths, x, y)), ct);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _dispatcher.InvokeAsync(Close);
}
