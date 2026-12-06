namespace Cails.Platform.Abstractions.Menus.Types;

/// <summary>
/// Immutable definition of a single item in a native application, window, or context menu.
/// </summary>
/// <param name="Id">Unique identifier of the item.</param>
/// <param name="Label">Display text shown to the user.</param>
/// <param name="Kind">Structural kind of menu item.</param>
/// <param name="Accelerator">Optional cross-platform keyboard shortcut (e.g., <c>CmdOrCtrl+N</c>).</param>
/// <param name="Enabled">Whether the item can be invoked.</param>
/// <param name="Checked">Whether a checkbox or radio item is currently selected.</param>
/// <param name="Role">Optional standard OS role name.</param>
/// <param name="OnClick">Optional callback invoked when clicked.</param>
/// <param name="Submenu">Optional nested submenu items.</param>
public sealed record MenuItemDefinition(
    string Id,
    string Label,
    MenuItemKind Kind = MenuItemKind.Action,
    string? Accelerator = null,
    bool Enabled = true,
    bool Checked = false,
    string? Role = null,
    Action? OnClick = null,
    IReadOnlyList<MenuItemDefinition>? Submenu = null);
