using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Menus;
using Cails.Platform.Windows.Windowing;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows Win32 <c>HMENU</c> application and context menu service.
/// </summary>
public sealed class WindowsMenuService : IMenuService
{
    private readonly List<nint> _attachedWindows = [];
    private nint _appMenuHandle;
    private nint _accelHandle;

    /// <summary>Gets the most recently configured application menu.</summary>
    public MenuDefinition? CurrentApplicationMenu { get; private set; }

    /// <summary>Gets the command and accelerator dispatch table backing the application menu bar.</summary>
    public WindowsMenuCommandTable CommandTable { get; } = new(0x8000);

    /// <summary>Gets the isolated command table backing popup/context menus (never mutates <see cref="CommandTable"/>).</summary>
    public WindowsMenuCommandTable PopupCommandTable { get; } = new(0x9000);

    internal nint AcceleratorTableHandle => _accelHandle;

    internal void AttachWindow(nint hwnd)
    {
        if (hwnd == 0) { return; }
        _attachedWindows.Add(hwnd);
        if (_appMenuHandle != 0 && OperatingSystem.IsWindows())
        {
            _ = Win32MenuInterop.SetMenu(hwnd, _appMenuHandle);
            _ = User32Interop.DrawMenuBar(hwnd);
        }
    }

    internal void DetachWindow(nint hwnd) => _attachedWindows.Remove(hwnd);

    /// <inheritdoc />
    public void SetApplicationMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        CurrentApplicationMenu = menu;
        CommandTable.Rebuild(menu);
        if (OperatingSystem.IsWindows())
        {
            if (_appMenuHandle != 0) { _ = Win32MenuInterop.DestroyMenu(_appMenuHandle); _appMenuHandle = 0; }
            if (_accelHandle != 0) { _ = User32Interop.DestroyAcceleratorTable(_accelHandle); _accelHandle = 0; }
            _appMenuHandle = CommandTable.BuildNativeMenu(menu.Items, isPopup: false);
            _accelHandle = CommandTable.BuildNativeAcceleratorTable();
            foreach (var hwnd in _attachedWindows)
            {
                _ = Win32MenuInterop.SetMenu(hwnd, _appMenuHandle);
                _ = User32Interop.DrawMenuBar(hwnd);
            }
        }
    }

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
        var ownerHwnd = window is WindowsWindowHandle w ? w.NativeHandle : 0;
        ShowPopupAt(ownerHwnd, menu, x, y);
    }

    internal void ShowPopupAt(nint ownerHwnd, MenuDefinition menu, int? x = null, int? y = null)
    {
        PopupCommandTable.Rebuild(menu);
        if (!OperatingSystem.IsWindows()) { return; }

        var popup = PopupCommandTable.BuildNativeMenu(menu.Items, isPopup: true);
        if (popup == 0) { return; }
        try
        {
            var px = x ?? 0;
            var py = y ?? 0;
            if ((x is null || y is null) && User32Interop.GetCursorPos(out var pt))
            {
                px = x ?? pt.X;
                py = y ?? pt.Y;
            }

            if (ownerHwnd != 0) { _ = User32Interop.SetForegroundWindow(ownerHwnd); }
            _ = Win32MenuInterop.TrackPopupMenu(popup, Win32MenuInterop.TpmRightButton, px, py, 0, ownerHwnd, 0);
        }
        finally
        {
            _ = Win32MenuInterop.DestroyMenu(popup);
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
        return (CommandTable.TryGetCommandId(itemId, out var cmd) && CommandTable.TryDispatchCommandId(cmd))
            || (PopupCommandTable.TryGetCommandId(itemId, out var pcmd) && PopupCommandTable.TryDispatchCommandId(pcmd));
    }

    internal bool TryDispatchCommandId(uint commandId)
        => CommandTable.TryDispatchCommandId(commandId) || PopupCommandTable.TryDispatchCommandId(commandId);
}
