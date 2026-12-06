using Cails.Platform.Abstractions.Tray.Types;

namespace Cails.Platform.Abstractions.Tray;

/// <summary>
/// Native system tray / menu bar management contract.
/// </summary>
public interface ITrayService
{
    /// <summary>
    /// Gets a value indicating whether at least one tray icon is currently active.
    /// </summary>
    bool HasActiveIcon { get; }

    /// <summary>
    /// Creates and displays a native system tray icon.
    /// </summary>
    /// <param name="options">Tray icon configuration.</param>
    ITrayHandle Create(TrayOptions options);
}
