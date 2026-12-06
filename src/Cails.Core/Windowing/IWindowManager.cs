using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Windowing;

/// <summary>
/// Manages desktop window creation, lookup, focus tracking, and application keep-alive behavior.
/// </summary>
public interface IWindowManager
{
    /// <summary>
    /// Gets a snapshot of all currently open windows.
    /// </summary>
    IReadOnlyList<IWindowHandle> All { get; }

    /// <summary>
    /// Gets the current number of open windows.
    /// </summary>
    int Count { get; }

    /// <summary>
    /// Gets the designated main window, if one is currently open.
    /// </summary>
    IWindowHandle? Main { get; }

    /// <summary>
    /// Gets the currently focused window, if any.
    /// </summary>
    IWindowHandle? Focused { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the application stays alive when zero windows are open.
    /// </summary>
    bool KeepAlive { get; set; }

    /// <summary>
    /// Raised whenever a new window is created and registered.
    /// </summary>
    event EventHandler<IWindowHandle>? WindowCreated;

    /// <summary>
    /// Raised whenever a registered window closes.
    /// </summary>
    event EventHandler<IWindowHandle>? WindowClosed;

    /// <summary>
    /// Looks up an open window by its unique identifier.
    /// </summary>
    /// <param name="windowId">Window identifier (e.g., <c>w1</c>).</param>
    /// <param name="window">The matching window handle if found.</param>
    bool TryGet(string windowId, out IWindowHandle? window);

    /// <summary>
    /// Creates and registers the application's primary window on the UI thread.
    /// </summary>
    /// <param name="options">Validated window configuration.</param>
    /// <param name="windowId">Optional explicit window identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<IWindowHandle> CreateMainAsync(WindowOptions options, string? windowId = null, CancellationToken ct = default);

    /// <summary>
    /// Creates and registers a new desktop window on the UI thread.
    /// </summary>
    /// <param name="options">Validated window configuration.</param>
    /// <param name="windowId">Optional explicit window identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<IWindowHandle> CreateAsync(WindowOptions options, string? windowId = null, CancellationToken ct = default);

    /// <summary>
    /// Closes a specific window by identifier on the UI thread.
    /// </summary>
    /// <param name="windowId">Identifier of the window to close.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask CloseAsync(string windowId, CancellationToken ct = default);
}
