using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Linux.Interop;
using Cails.Platform.Linux.Menus;

namespace Cails.Platform.Linux.Services;

internal sealed class LinuxGtkMenuBuilder
{
    private readonly List<GCHandle> _callbackHandles = [];

    internal unsafe void PopulateShell(
        nint shell,
        nint accelGroup,
        IReadOnlyList<MenuItemDefinition> items,
        IReadOnlyDictionary<string, bool> enabledMap,
        IReadOnlyDictionary<string, bool> checkedMap,
        Dictionary<string, List<nint>> nativeItems)
    {
        foreach (var item in items)
        {
            if (item.Submenu is { Count: > 0 })
            {
                var sub = LinuxDesktopInterop.NewPopupMenu();
                PopulateShell(sub, accelGroup, item.Submenu, enabledMap, checkedMap, nativeItems);
                LinuxDesktopInterop.AppendSubmenu(shell, item.Label, sub);
                continue;
            }

            var gtkAccel = AcceleratorParser.TryParse(item.Accelerator, isMacOS: false, out var parsed) && parsed is not null
                ? LinuxAcceleratorFormatter.ToAcceleratorString(parsed)
                : null;
            nint cbData = 0;
            delegate* unmanaged[Cdecl]<nint, void> cbPtr = null;
            if (item.OnClick is not null)
            {
                var gc = GCHandle.Alloc(item.OnClick);
                _callbackHandles.Add(gc);
                cbData = GCHandle.ToIntPtr(gc);
                cbPtr = &OnMenuActivated;
            }

            var isEnabled = !enabledMap.TryGetValue(item.Id, out var en) || en;
            var isChecked = checkedMap.TryGetValue(item.Id, out var ch) && ch;
            var nativeItem = LinuxDesktopInterop.AppendMenuItem(
                shell, accelGroup, item.Label, (int)item.Kind, gtkAccel,
                isEnabled ? 1 : 0, isChecked ? 1 : 0, cbPtr, cbData);

            if (nativeItem != 0)
            {
                if (!nativeItems.TryGetValue(item.Id, out var list))
                {
                    list = [];
                    nativeItems[item.Id] = list;
                }

                list.Add(nativeItem);
            }
        }
    }

    internal void ReleaseCallbacks()
    {
        foreach (var gc in _callbackHandles)
        {
            if (gc.IsAllocated)
            {
                gc.Free();
            }
        }

        _callbackHandles.Clear();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnMenuActivated(nint userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is Action callback) { callback(); }
        }
        catch { /* Never unwind across native GTK frames. */ }
    }
}
