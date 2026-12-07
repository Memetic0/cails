using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Windowing;

internal sealed class WindowEventSubscription : IDisposable
{
    private readonly IWindowHandle _window;
    private readonly EventHandler<WindowFocusChangedEventArgs> _onFocus;
    private readonly EventHandler<WindowBoundsChangedEventArgs> _onMove;
    private readonly EventHandler<WindowBoundsChangedEventArgs> _onResize;
    private readonly EventHandler<WindowClosingEventArgs> _onClosing;
    private readonly EventHandler _onClosed;
    private int _disposed;

    internal WindowEventSubscription(
        IWindowHandle window,
        Action<IWindowHandle, bool> onFocusChanged,
        Action<IWindowHandle, WindowBounds> onBoundsChanged,
        Action<IWindowHandle> onClosing,
        Action<IWindowHandle> onClosed)
    {
        _window = window;
        _onFocus = (_, e) => onFocusChanged(window, e.IsFocused);
        _onMove = (_, e) => onBoundsChanged(window, e.Bounds);
        _onResize = (_, e) => onBoundsChanged(window, e.Bounds);
        _onClosing = (_, _) => onClosing(window);
        _onClosed = (_, _) => onClosed(window);

        _window.FocusChanged += _onFocus;
        _window.Moved += _onMove;
        _window.Resized += _onResize;
        _window.Closing += _onClosing;
        _window.Closed += _onClosed;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) { return; }
        _window.FocusChanged -= _onFocus;
        _window.Moved -= _onMove;
        _window.Resized -= _onResize;
        _window.Closing -= _onClosing;
        _window.Closed -= _onClosed;
    }
}
