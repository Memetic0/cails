using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Platform.Abstractions.Hosting;

/// <summary>
/// Abstraction representing the OS-specific native desktop runtime backend.
/// </summary>
public interface IPlatformHost : IAsyncDisposable
{
    /// <summary>
    /// Gets a human-readable identifier for the platform backend (e.g., Windows.WebView2, Mock).
    /// </summary>
    string PlatformName { get; }

    /// <summary>
    /// Gets the main-thread UI dispatcher for this host.
    /// </summary>
    IUiDispatcher Dispatcher { get; }

    /// <summary>
    /// Gets the native application and context menu service.
    /// </summary>
    IMenuService Menus { get; }

    /// <summary>
    /// Gets the native file and message dialog service.
    /// </summary>
    IDialogService Dialogs { get; }

    /// <summary>
    /// Gets the native system tray / menu bar service.
    /// </summary>
    ITrayService Tray { get; }

    /// <summary>
    /// Gets the native OS clipboard service.
    /// </summary>
    IClipboardService Clipboard { get; }

    /// <summary>
    /// Gets the native display and monitor enumeration service.
    /// </summary>
    IScreenService Screens { get; }

    /// <summary>
    /// Gets the currently detected operating system theme.
    /// </summary>
    WindowTheme SystemTheme { get; }

    /// <summary>
    /// Raised once the native event loop is initialized and ready to create windows.
    /// </summary>
    event EventHandler? Ready;

    /// <summary>
    /// Raised when a secondary process forwards launch arguments to this host.
    /// </summary>
    event EventHandler<SecondInstanceEventArgs>? SecondInstanceLaunched;

    /// <summary>
    /// Raised before the native event loop terminates, allowing cancellation.
    /// </summary>
    event EventHandler<BeforeQuitEventArgs>? BeforeQuit;

    /// <summary>
    /// Raised when the operating system theme changes.
    /// </summary>
    event EventHandler<ThemeChangedEventArgs>? ThemeChanged;

    /// <summary>
    /// Creates a new native window hosting an OS WebView. Must be called on the UI thread.
    /// </summary>
    /// <param name="windowId">Unique identifier assigned to the window.</param>
    /// <param name="options">Validated window configuration options.</param>
    IWindowHandle CreateWindow(string windowId, WindowOptions options);

    /// <summary>
    /// Starts the native application event loop and completes with the process exit code when shutdown finishes.
    /// </summary>
    /// <param name="ct">Cancellation token that triggers a graceful shutdown when cancelled.</param>
    Task<int> RunAsync(CancellationToken ct = default);

    /// <summary>
    /// Requests graceful shutdown of the platform event loop.
    /// </summary>
    /// <param name="exitCode">The exit code to return from <see cref="RunAsync"/>.</param>
    void RequestShutdown(int exitCode = 0);
}
