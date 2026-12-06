namespace Cails.Platform.Abstractions.Menus.Types;

/// <summary>
/// Identifies the structural kind of a native menu item.
/// </summary>
public enum MenuItemKind
{
    /// <summary>
    /// Standard clickable command item.
    /// </summary>
    Action = 0,

    /// <summary>
    /// Container item opening a child submenu.
    /// </summary>
    Submenu = 1,

    /// <summary>
    /// Toggleable checkbox item.
    /// </summary>
    Checkbox = 2,

    /// <summary>
    /// Mutually exclusive radio item.
    /// </summary>
    Radio = 3,

    /// <summary>
    /// Visual divider line between items.
    /// </summary>
    Separator = 4,

    /// <summary>
    /// Standard OS role item (e.g., Copy, Paste, Quit).
    /// </summary>
    Role = 5,
}
