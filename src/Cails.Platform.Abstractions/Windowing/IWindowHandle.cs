using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Platform.Abstractions.Windowing;

/// <summary>
/// Handle to a native OS top-level window hosting an <see cref="IWebViewHandle"/>.
/// </summary>
public interface IWindowHandle : IAsyncDisposable
{
    /// <summary>
    /// Gets the unique identifier assigned to this window.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Gets the current window title.
    /// </summary>
    string Title { get; }

    /// <summary>
    /// Gets the current logical bounds of the window.
    /// </summary>
    WindowBounds Bounds { get; }

    /// <summary>
    /// Gets the current presentation state of the window.
    /// </summary>
    WindowState State { get; }

    /// <summary>
    /// Gets a value indicating whether the window is currently visible.
    /// </summary>
    bool IsVisible { get; }

    /// <summary>
    /// Gets a value indicating whether the window currently has OS focus.
    /// </summary>
    bool IsFocused { get; }

    /// <summary>
    /// Gets a value indicating whether the window stays above standard windows.
    /// </summary>
    bool AlwaysOnTop { get; }

    /// <summary>
    /// Gets the OS-native WebView hosted inside this window.
    /// </summary>
    IWebViewHandle WebView { get; }

    /// <summary>
    /// Raised before the window closes, allowing cancellation.
    /// </summary>
    event EventHandler<WindowClosingEventArgs>? Closing;

    /// <summary>
    /// Raised after the window has closed and released native resources.
    /// </summary>
    event EventHandler? Closed;

    /// <summary>
    /// Raised when the window is moved.
    /// </summary>
    event EventHandler<WindowBoundsChangedEventArgs>? Moved;

    /// <summary>
    /// Raised when the window is resized.
    /// </summary>
    event EventHandler<WindowBoundsChangedEventArgs>? Resized;

    /// <summary>
    /// Raised when the window state changes.
    /// </summary>
    event EventHandler<WindowStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Raised when the window gains or loses focus.
    /// </summary>
    event EventHandler<WindowFocusChangedEventArgs>? FocusChanged;

    /// <summary>
    /// Raised when files are dropped onto the window from the OS shell.
    /// </summary>
    event EventHandler<FilesDroppedEventArgs>? FilesDropped;

    /// <summary>
    /// Shows the window on screen. Must be called on the UI thread.
    /// </summary>
    void Show();

    /// <summary>
    /// Hides the window without closing it. Must be called on the UI thread.
    /// </summary>
    void Hide();

    /// <summary>
    /// Brings the window to the foreground and gives it input focus. Must be called on the UI thread.
    /// </summary>
    void Focus();

    /// <summary>
    /// Centers the window within the active monitor work area. Must be called on the UI thread.
    /// </summary>
    void Center();

    /// <summary>
    /// Updates the window title text. Must be called on the UI thread.
    /// </summary>
    /// <param name="title">The new title string.</param>
    void SetTitle(string title);

    /// <summary>
    /// Updates the window position and size. Must be called on the UI thread.
    /// </summary>
    /// <param name="bounds">The validated target bounds.</param>
    void SetBounds(WindowBounds bounds);

    /// <summary>
    /// Changes the presentation state of the window. Must be called on the UI thread.
    /// </summary>
    /// <param name="state">The target window state.</param>
    void SetState(WindowState state);

    /// <summary>
    /// Configures whether the window remains above standard windows. Must be called on the UI thread.
    /// </summary>
    /// <param name="alwaysOnTop"><see langword="true"/> to float above standard windows.</param>
    void SetAlwaysOnTop(bool alwaysOnTop);

    /// <summary>
    /// Begins an OS-native interactive window drag operation for frameless custom titlebars.
    /// </summary>
    void StartDragMove();

    /// <summary>
    /// Requests closure of this window. Must be called on the UI thread.
    /// </summary>
    void Close();
}
