using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;

namespace Cails.Platform.Abstractions.Menus;

/// <summary>
/// Native application, window, and context menu service contract.
/// </summary>
public interface IMenuService
{
    /// <summary>
    /// Sets the global application menu bar.
    /// </summary>
    /// <param name="menu">The menu definition to apply.</param>
    void SetApplicationMenu(MenuDefinition menu);

    /// <summary>
    /// Displays a popup context menu anchored to the specified window.
    /// </summary>
    /// <param name="window">Target window handle.</param>
    /// <param name="menu">Context menu definition.</param>
    /// <param name="x">Optional horizontal client coordinate.</param>
    /// <param name="y">Optional vertical client coordinate.</param>
    void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null);

    /// <summary>
    /// Dynamically enables or disables a previously registered menu item by its identifier.
    /// </summary>
    /// <param name="itemId">Unique identifier of the menu item.</param>
    /// <param name="enabled">Whether the item should be enabled.</param>
    void SetItemEnabled(string itemId, bool enabled);

    /// <summary>
    /// Dynamically updates the checked state of a checkbox or radio menu item by its identifier.
    /// </summary>
    /// <param name="itemId">Unique identifier of the menu item.</param>
    /// <param name="isChecked">Whether the item should be checked.</param>
    void SetItemChecked(string itemId, bool isChecked);

    /// <summary>
    /// Programmatically invokes an enabled menu item by its identifier, returning <see langword="true"/> if invoked.
    /// </summary>
    /// <param name="itemId">Unique identifier of the menu item.</param>
    bool TryInvokeItem(string itemId);
}
