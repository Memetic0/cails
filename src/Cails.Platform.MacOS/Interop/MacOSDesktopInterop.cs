using System.Runtime.InteropServices;
using Cails.Platform.MacOS.Interop.Types;

namespace Cails.Platform.MacOS.Interop;

internal static unsafe partial class MacOSDesktopInterop
{
    private const string Lib = "cails_macos";

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_create", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint MenuCreate(string title);

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_add_item", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint MenuAddItem(
        nint menu,
        string title,
        string keyEquiv,
        uint modifiers,
        string? selectorName,
        int kind,
        int enabled,
        int isChecked,
        delegate* unmanaged[Cdecl]<nint, void> onClick,
        nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_add_submenu", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void MenuAddSubmenu(nint parentMenu, string title, nint childMenu);

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_set_app_menu")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void MenuSetAppMenu(nint mainMenu);

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_popup")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void MenuPopup(nint menu, nint windowHandle, int x, int y);

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_destroy")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void MenuDestroy(nint menu);

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_item_set_enabled")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void MenuItemSetEnabled(nint item, int enabled);

    [LibraryImport(Lib, EntryPoint = "cails_macos_menu_item_set_checked")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void MenuItemSetChecked(nint item, int isChecked);

    [LibraryImport(Lib, EntryPoint = "cails_macos_dialog_open", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int DialogOpen(
        nint ownerWindow,
        string? title,
        string? defaultDir,
        int allowMultiple,
        int selectDirectories,
        string? extensionsCsv,
        byte* outBuf,
        int outBufLen);

    [LibraryImport(Lib, EntryPoint = "cails_macos_dialog_save", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int DialogSave(
        nint ownerWindow,
        string? title,
        string? defaultDir,
        string? defaultName,
        string? extensionsCsv,
        byte* outBuf,
        int outBufLen);

    [LibraryImport(Lib, EntryPoint = "cails_macos_dialog_message", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int DialogMessage(nint ownerWindow, string title, string message, int kind, int buttons);

    [LibraryImport(Lib, EntryPoint = "cails_macos_status_item_create", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint StatusItemCreate(
        string tooltip,
        byte* pngBytes,
        int pngLen,
        int isTemplate,
        delegate* unmanaged[Cdecl]<nint, void> onClick,
        nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_macos_status_item_set_tooltip", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void StatusItemSetTooltip(nint handle, string tooltip);

    [LibraryImport(Lib, EntryPoint = "cails_macos_status_item_set_icon")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void StatusItemSetIcon(nint handle, byte* pngBytes, int pngLen, int isTemplate);

    [LibraryImport(Lib, EntryPoint = "cails_macos_status_item_set_menu")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void StatusItemSetMenu(nint handle, nint menu);

    [LibraryImport(Lib, EntryPoint = "cails_macos_status_item_destroy")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void StatusItemDestroy(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_macos_clipboard_set_text", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void ClipboardSetText(string utf8Text);

    [LibraryImport(Lib, EntryPoint = "cails_macos_clipboard_get_text")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int ClipboardGetText(byte* outBuf, int outBufLen);

    [LibraryImport(Lib, EntryPoint = "cails_macos_clipboard_clear")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void ClipboardClear();

    [LibraryImport(Lib, EntryPoint = "cails_macos_get_screens")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int GetScreens(MacOSMonitorRect* outScreens, int maxCount);

    [LibraryImport(Lib, EntryPoint = "cails_macos_watch_theme")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void WatchTheme(delegate* unmanaged[Cdecl]<int, nint, void> cb, nint userData);
}
