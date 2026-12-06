using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Menus;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows Win32 <c>HMENU</c> application and context menu service.
/// </summary>
public sealed class WindowsMenuService : IMenuService
{
    private nint _appMenuHandle;

    /// <summary>Gets the most recently configured application menu.</summary>
    public MenuDefinition? CurrentApplicationMenu { get; private set; }

    /// <summary>Gets the command and accelerator dispatch table backing this menu service.</summary>
    public WindowsMenuCommandTable CommandTable { get; } = new();

    /// <inheritdoc />
    public void SetApplicationMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        CurrentApplicationMenu = menu;
        CommandTable.Rebuild(menu);
        if (_appMenuHandle != 0 && OperatingSystem.IsWindows())
        {
            Win32MenuInterop.DestroyMenu(_appMenuHandle);
            _appMenuHandle = 0;
        }

        _appMenuHandle = CommandTable.BuildNativeMenu(menu.Items, isPopup: false);
    }

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
        CommandTable.Rebuild(menu);
        if (!OperatingSystem.IsWindows()) { return; }

        var popup = CommandTable.BuildNativeMenu(menu.Items, isPopup: true);
        if (popup != 0)
        {
            Win32MenuInterop.TrackPopupMenu(popup, Win32MenuInterop.TpmRightButton, x ?? 0, y ?? 0, 0, 0, 0);
            Win32MenuInterop.DestroyMenu(popup);
        }
    }

    /// <inheritdoc />
    public void SetItemEnabled(string itemId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        CommandTable.SetEnabled(itemId, enabled, _appMenuHandle);
    }

    /// <inheritdoc />
    public void SetItemChecked(string itemId, bool isChecked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        CommandTable.SetChecked(itemId, isChecked, _appMenuHandle);
    }

    /// <inheritdoc />
    public bool TryInvokeItem(string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        return CommandTable.TryGetCommandId(itemId, out var cmd) && CommandTable.TryDispatchCommandId(cmd);
    }
}
