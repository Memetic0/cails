using Cails.Core.Hosting.Types;
using Cails.Core.Lifecycle.Types;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Tray;
using Microsoft.Extensions.Configuration;

namespace Cails.Core.Hosting;

/// <summary>
/// Core contract for a configured Cails desktop application host.
/// </summary>
public interface ICailsApp : IAsyncDisposable
{
    /// <summary>Gets the current deterministic lifecycle state of the application.</summary>
    CailsAppState State { get; }
    /// <summary>Gets the root dependency injection service provider.</summary>
    IServiceProvider Services { get; }
    /// <summary>Gets the application's configuration root.</summary>
    IConfiguration Configuration { get; }
    /// <summary>Gets the active platform backend.</summary>
    IPlatformHost Platform { get; }
    /// <summary>Gets the UI thread dispatcher.</summary>
    IUiDispatcher Dispatcher { get; }
    /// <summary>Gets the application options.</summary>
    CailsAppOptions Options { get; }
    /// <summary>Gets the multi-window manager.</summary>
    IWindowManager Windows { get; }
    /// <summary>Gets the native application and context menu service.</summary>
    IMenuService Menus { get; }
    /// <summary>Gets the native file and message dialog service.</summary>
    IDialogService Dialogs { get; }
    /// <summary>Gets the native system tray service.</summary>
    ITrayService Tray { get; }
    /// <summary>Gets the native clipboard service.</summary>
    IClipboardService Clipboard { get; }
    /// <summary>Gets the native screen/monitor enumeration service.</summary>
    IScreenService Screens { get; }

    /// <summary>Raised when the application transitions between <see cref="CailsAppState"/> values.</summary>
    event EventHandler<CailsAppState>? StateChanged;
    /// <summary>Raised when a secondary instance of this application forwards launch arguments.</summary>
    event EventHandler<SecondInstanceEventArgs>? SecondInstanceLaunched;

    /// <summary>Requests graceful shutdown of the running application.</summary>
    void Quit(int exitCode = 0);

    /// <summary>Executes the full application lifecycle until shutdown completes.</summary>
    Task<int> RunAsync(CancellationToken ct = default);
}
