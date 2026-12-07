using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Windows.Interop;

namespace Cails.Platform.Windows.Menus;

/// <summary>
/// Maps Cails menu item definitions to Win32 <c>WM_COMMAND</c> identifiers, keyboard accelerators, and <c>HMENU</c> trees.
/// </summary>
public sealed class WindowsMenuCommandTable
{
    private readonly uint _baseCommandId;
    private readonly Dictionary<string, uint> _idToCommand = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, MenuItemDefinition> _commandToItem = [];
    private readonly Dictionary<uint, bool> _enabled = [];
    private readonly Dictionary<uint, bool> _checked = [];
    private readonly Dictionary<(AcceleratorModifiers Modifiers, ushort VirtualKey), uint> _accelerators = [];
    private uint _nextCommandId;

    /// <summary>Initializes a new instance of the <see cref="WindowsMenuCommandTable"/> class.</summary>
    public WindowsMenuCommandTable(uint baseCommandId = 0x8000)
    {
        _baseCommandId = baseCommandId;
        _nextCommandId = baseCommandId;
    }

    /// <summary>Gets the number of registered command items.</summary>
    public int Count => _commandToItem.Count;

    /// <summary>Resets the command table and indexes all items in the provided menu tree.</summary>
    public void Rebuild(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        _idToCommand.Clear();
        _commandToItem.Clear();
        _enabled.Clear();
        _checked.Clear();
        _accelerators.Clear();
        _nextCommandId = _baseCommandId;
        IndexRecursive(menu.Items);
    }

    /// <summary>Gets the Win32 command ID assigned to an item identifier, if present.</summary>
    public bool TryGetCommandId(string itemId, out uint commandId) => _idToCommand.TryGetValue(itemId, out commandId);

    /// <summary>Returns whether a registered item is currently enabled.</summary>
    public bool IsEnabled(string itemId) => _idToCommand.TryGetValue(itemId, out var cmd) && _enabled.GetValueOrDefault(cmd, true);

    /// <summary>Returns whether a registered item is currently checked.</summary>
    public bool IsChecked(string itemId) => _idToCommand.TryGetValue(itemId, out var cmd) && _checked.GetValueOrDefault(cmd, false);

    /// <summary>Updates enabled state for an item ID and optional native <c>HMENU</c>.</summary>
    public void SetEnabled(string itemId, bool enabled, nint hMenu = 0)
    {
        if (!_idToCommand.TryGetValue(itemId, out var cmd)) { return; }
        _enabled[cmd] = enabled;
        if (hMenu != 0 && OperatingSystem.IsWindows())
        {
            var flags = Win32MenuInterop.MfByCommand | (enabled ? Win32MenuInterop.MfEnabled : Win32MenuInterop.MfGrayed);
            _ = Win32MenuInterop.EnableMenuItem(hMenu, cmd, flags);
        }
    }

    /// <summary>Updates checked state for an item ID and optional native <c>HMENU</c>.</summary>
    public void SetChecked(string itemId, bool isChecked, nint hMenu = 0)
    {
        if (!_idToCommand.TryGetValue(itemId, out var cmd)) { return; }
        _checked[cmd] = isChecked;
        if (hMenu != 0 && OperatingSystem.IsWindows())
        {
            var flags = Win32MenuInterop.MfByCommand | (isChecked ? Win32MenuInterop.MfChecked : Win32MenuInterop.MfUnchecked);
            _ = Win32MenuInterop.CheckMenuItem(hMenu, cmd, flags);
        }
    }

    /// <summary>Dispatches a Win32 <c>WM_COMMAND</c> identifier if the item exists and is enabled.</summary>
    public bool TryDispatchCommandId(uint commandId)
    {
        if (!_commandToItem.TryGetValue(commandId, out var item) || !_enabled.GetValueOrDefault(commandId, true))
        {
            return false;
        }

        item.OnClick?.Invoke();
        return true;
    }

    /// <summary>Dispatches a parsed Windows keyboard shortcut if bound to an enabled item.</summary>
    public bool TryDispatchAccelerator(AcceleratorModifiers modifiers, ushort virtualKey)
        => _accelerators.TryGetValue((modifiers, virtualKey), out var cmd) && TryDispatchCommandId(cmd);

    /// <summary>Materializes a Win32 <c>HACCEL</c> accelerator table for registered shortcuts when on Windows.</summary>
    public unsafe nint BuildNativeAcceleratorTable()
    {
        if (!OperatingSystem.IsWindows() || _accelerators.Count == 0) { return 0; }
        var entries = new Interop.Types.Win32Accel[_accelerators.Count];
        var idx = 0;
        foreach (var ((mods, vk), cmd) in _accelerators)
        {
            byte fVirt = 0x01; // FVIRTKEY
            if (mods.HasFlag(AcceleratorModifiers.Ctrl)) { fVirt |= 0x08; }
            if (mods.HasFlag(AcceleratorModifiers.Alt)) { fVirt |= 0x10; }
            if (mods.HasFlag(AcceleratorModifiers.Shift)) { fVirt |= 0x04; }
            entries[idx++] = new Interop.Types.Win32Accel { FVirt = fVirt, Key = vk, Cmd = (ushort)cmd };
        }

        fixed (Interop.Types.Win32Accel* ptr = entries)
        {
            return User32Interop.CreateAcceleratorTableW(ptr, entries.Length);
        }
    }

    /// <summary>Materializes a Win32 <c>HMENU</c> tree when running on Windows.</summary>
    public nint BuildNativeMenu(IReadOnlyList<MenuItemDefinition> items, bool isPopup)
    {
        if (!OperatingSystem.IsWindows()) { return 0; }
        var handle = isPopup ? Win32MenuInterop.CreatePopupMenu() : Win32MenuInterop.CreateMenu();
        PopulateNativeMenu(handle, items);
        return handle;
    }

    private void PopulateNativeMenu(nint hMenu, IReadOnlyList<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            if (item.Kind == MenuItemKind.Separator)
            {
                Win32MenuInterop.AppendMenuW(hMenu, Win32MenuInterop.MfSeparator, 0, null);
                continue;
            }

            if (item.Submenu is { Count: > 0 })
            {
                var sub = Win32MenuInterop.CreatePopupMenu();
                PopulateNativeMenu(sub, item.Submenu);
                Win32MenuInterop.AppendMenuW(hMenu, Win32MenuInterop.MfPopup | Win32MenuInterop.MfString, (nuint)sub, item.Label);
                continue;
            }

            var cmd = _idToCommand.GetValueOrDefault(item.Id, _nextCommandId++);
            var flags = Win32MenuInterop.MfString
                | (_enabled.GetValueOrDefault(cmd, item.Enabled) ? Win32MenuInterop.MfEnabled : Win32MenuInterop.MfGrayed)
                | (_checked.GetValueOrDefault(cmd, item.Checked) ? Win32MenuInterop.MfChecked : Win32MenuInterop.MfUnchecked);
            var caption = string.IsNullOrWhiteSpace(item.Accelerator) ? item.Label : $"{item.Label}\t{item.Accelerator}";
            Win32MenuInterop.AppendMenuW(hMenu, flags, cmd, caption);
        }
    }

    private void IndexRecursive(IReadOnlyList<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            var cmd = _nextCommandId++;
            _idToCommand[item.Id] = cmd;
            _commandToItem[cmd] = item;
            _enabled[cmd] = item.Enabled;
            _checked[cmd] = item.Checked;

            if (AcceleratorParser.TryParse(item.Accelerator, isMacOS: false, out var parsed) && parsed is not null)
            {
                var vk = WindowsVirtualKeyMapper.ToVirtualKey(parsed.Key);
                if (vk != 0) { _accelerators[(parsed.Modifiers, vk)] = cmd; }
            }

            if (item.Submenu is { Count: > 0 }) { IndexRecursive(item.Submenu); }
        }
    }
}
