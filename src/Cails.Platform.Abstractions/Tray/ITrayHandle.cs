using Cails.Platform.Abstractions.Menus.Types;

namespace Cails.Platform.Abstractions.Tray;

/// <summary>
/// Handle to an active OS system tray / status bar icon.
/// </summary>
public interface ITrayHandle : IDisposable
{
    /// <summary>
    /// Gets the current tooltip text of the tray icon.
    /// </summary>
    string Tooltip { get; }

    /// <summary>
    /// Raised when the user clicks the tray icon.
    /// </summary>
    event EventHandler? Clicked;

    /// <summary>
    /// Updates the tooltip displayed when hovering over the tray icon.
    /// </summary>
    /// <param name="tooltip">The updated tooltip text.</param>
    void SetTooltip(string tooltip);

    /// <summary>
    /// Updates the PNG image displayed by the tray icon.
    /// </summary>
    /// <param name="iconPng">Encoded PNG bytes.</param>
    void SetIcon(ReadOnlyMemory<byte> iconPng);

    /// <summary>
    /// Attaches or replaces the context menu shown by the tray icon.
    /// </summary>
    /// <param name="menu">Menu definition.</param>
    void SetMenu(MenuDefinition menu);
}
