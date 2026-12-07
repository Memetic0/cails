using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.MacOS.Interop;
using Cails.Platform.MacOS.Menus;

namespace Cails.Platform.MacOS.Services;

internal sealed class MacOSNativeMenuBuilder
{
    private readonly List<GCHandle> _callbackHandles = [];
    private readonly List<nint> _ownedMenus = [];

    internal unsafe nint BuildNativeMenu(
        string title,
        IReadOnlyList<MenuItemDefinition> items,
        IReadOnlyDictionary<string, bool> enabledMap,
        IReadOnlyDictionary<string, bool> checkedMap,
        IDictionary<string, nint> nativeItems,
        bool trackForRelease)
    {
        var menuPtr = MacOSDesktopInterop.MenuCreate(title);
        if (trackForRelease && menuPtr != 0) { _ownedMenus.Add(menuPtr); }

        foreach (var item in items)
        {
            if (item.Submenu is { Count: > 0 })
            {
                var child = BuildNativeMenu(item.Label, item.Submenu, enabledMap, checkedMap, nativeItems, trackForRelease: false);
                MacOSDesktopInterop.MenuAddSubmenu(menuPtr, item.Label, child);
                if (child != 0) { MacOSDesktopInterop.MenuDestroy(child); }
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
                enabledMap.GetValueOrDefault(item.Id, item.Enabled) ? 1 : 0,
                checkedMap.GetValueOrDefault(item.Id, item.Checked) ? 1 : 0,
                cbPtr, cbData);

            if (itemPtr != 0) { nativeItems[item.Id] = itemPtr; }
        }

        return menuPtr;
    }

    internal void ReleaseAll()
    {
        if (OperatingSystem.IsMacOS())
        {
            foreach (var menu in _ownedMenus) { if (menu != 0) { MacOSDesktopInterop.MenuDestroy(menu); } }
        }

        _ownedMenus.Clear();
        foreach (var gc in _callbackHandles) { if (gc.IsAllocated) { gc.Free(); } }
        _callbackHandles.Clear();
    }

    private static string ResolveKeyEquivalent(MenuItemDefinition item)
    {
        if (AcceleratorParser.TryParse(item.Accelerator, isMacOS: true, out var parsed) && parsed is not null)
        {
            return parsed.Key.Length == 1 ? parsed.Key.ToLowerInvariant() : parsed.Key;
        }

        return MacOSRoleSelectorMapper.ResolveKeyEquivalent(item.Role);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnMenuInvoked(nint userData)
    {
        try { if (GCHandle.FromIntPtr(userData).Target is Action cb) { cb(); } }
        catch { /* Never unwind managed exceptions across AppKit NSMenu callbacks. */ }
    }
}
