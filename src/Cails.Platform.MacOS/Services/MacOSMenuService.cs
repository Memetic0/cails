using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.MacOS.Interop;
using Cails.Platform.MacOS.Menus;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS AppKit <c>NSMenu</c> application and context menu service with responder-chain Edit role wiring.
/// </summary>
public sealed class MacOSMenuService : IMenuService
{
    private readonly Dictionary<string, MenuItemDefinition> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _enabled = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _checked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _selectors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, nint> _nativeItems = new(StringComparer.Ordinal);
    private readonly List<GCHandle> _callbackHandles = [];

    /// <summary>Gets the most recently configured application menu.</summary>
    public MenuDefinition? CurrentApplicationMenu { get; private set; }

    /// <summary>Gets the Objective-C selector bound to a registered item identifier, if any.</summary>
    public string? GetBoundSelector(string itemId) => _selectors.GetValueOrDefault(itemId);

    /// <summary>Returns whether a registered menu item is currently enabled.</summary>
    public bool IsItemEnabled(string itemId) => _enabled.GetValueOrDefault(itemId, false);

    /// <summary>Returns whether a registered menu item is currently checked.</summary>
    public bool IsItemChecked(string itemId) => _checked.GetValueOrDefault(itemId, false);

    /// <inheritdoc />
    public void SetApplicationMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        CurrentApplicationMenu = menu;
        ReleaseCallbacks();
        _items.Clear();
        _enabled.Clear();
        _checked.Clear();
        _selectors.Clear();
        _nativeItems.Clear();
        IndexRecursive(menu.Items);

        if (OperatingSystem.IsMacOS())
        {
            var root = BuildNativeMenu("MainMenu", menu.Items);
            MacOSDesktopInterop.MenuSetAppMenu(root);
        }
    }

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
        IndexRecursive(menu.Items);

        if (OperatingSystem.IsMacOS())
        {
            var popup = BuildNativeMenu("Context", menu.Items);
            MacOSDesktopInterop.MenuPopup(popup, 0, x ?? 0, y ?? 0);
        }
    }

    /// <inheritdoc />
    public void SetItemEnabled(string itemId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        _enabled[itemId] = enabled;
        if (OperatingSystem.IsMacOS() && _nativeItems.TryGetValue(itemId, out var ptr) && ptr != 0)
        {
            MacOSDesktopInterop.MenuItemSetEnabled(ptr, enabled ? 1 : 0);
        }
    }

    /// <inheritdoc />
    public void SetItemChecked(string itemId, bool isChecked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        _checked[itemId] = isChecked;
        if (OperatingSystem.IsMacOS() && _nativeItems.TryGetValue(itemId, out var ptr) && ptr != 0)
        {
            MacOSDesktopInterop.MenuItemSetChecked(ptr, isChecked ? 1 : 0);
        }
    }

    /// <inheritdoc />
    public bool TryInvokeItem(string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        if (!_items.TryGetValue(itemId, out var item) || (_enabled.TryGetValue(itemId, out var en) && !en))
        {
            return false;
        }

        item.OnClick?.Invoke();
        return true;
    }

    private unsafe nint BuildNativeMenu(string title, IReadOnlyList<MenuItemDefinition> items)
    {
        var menuPtr = MacOSDesktopInterop.MenuCreate(title);
        foreach (var item in items)
        {
            if (item.Submenu is { Count: > 0 })
            {
                var child = BuildNativeMenu(item.Label, item.Submenu);
                MacOSDesktopInterop.MenuAddSubmenu(menuPtr, item.Label, child);
                continue;
            }

            var selector = MacOSRoleSelectorMapper.ResolveSelector(item.Role);
            var keyEquiv = ResolveKeyEquivalent(item);
            var mods = AcceleratorParser.TryParse(item.Accelerator, isMacOS: true, out var parsed) && parsed is not null
                ? (uint)parsed.Modifiers
                : (string.IsNullOrEmpty(keyEquiv) ? 0u : (uint)AcceleratorModifiers.Meta);

            nint cbData = 0;
            delegate* unmanaged[Cdecl]<nint, void> cbPtr = null;
            if (selector is null && item.OnClick is not null)
            {
                var gc = GCHandle.Alloc(item.OnClick);
                _callbackHandles.Add(gc);
                cbData = GCHandle.ToIntPtr(gc);
                cbPtr = &OnMenuInvoked;
            }

            var itemPtr = MacOSDesktopInterop.MenuAddItem(
                menuPtr, item.Label, keyEquiv, mods, selector, (int)item.Kind,
                _enabled.GetValueOrDefault(item.Id, item.Enabled) ? 1 : 0,
                _checked.GetValueOrDefault(item.Id, item.Checked) ? 1 : 0,
                cbPtr, cbData);

            if (itemPtr != 0) { _nativeItems[item.Id] = itemPtr; }
        }

        return menuPtr;
    }

    private static string ResolveKeyEquivalent(MenuItemDefinition item)
    {
        if (AcceleratorParser.TryParse(item.Accelerator, isMacOS: true, out var parsed) && parsed is not null)
        {
            return parsed.Key.Length == 1 ? parsed.Key.ToLowerInvariant() : parsed.Key;
        }

        return MacOSRoleSelectorMapper.ResolveKeyEquivalent(item.Role);
    }

    private void IndexRecursive(IReadOnlyList<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            _items[item.Id] = item;
            _enabled[item.Id] = item.Enabled;
            _checked[item.Id] = item.Checked;
            _selectors[item.Id] = MacOSRoleSelectorMapper.ResolveSelector(item.Role);
            if (item.Submenu is { Count: > 0 }) { IndexRecursive(item.Submenu); }
        }
    }

    private void ReleaseCallbacks()
    {
        foreach (var gc in _callbackHandles) { if (gc.IsAllocated) { gc.Free(); } }
        _callbackHandles.Clear();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnMenuInvoked(nint userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is Action cb) { cb(); }
    }
}
