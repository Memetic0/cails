using System.Runtime.InteropServices;
using Cails.Platform.Linux.Interop.Types;

namespace Cails.Platform.Linux.Interop;

internal static unsafe partial class LinuxDesktopInterop
{
    private const string Lib = "cails_linux";

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_get_accel_group")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint GetWindowAccelGroup(nint windowPeer);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_new_bar")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint NewMenuBar();

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_new_popup")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint NewPopupMenu();

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_append_item", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint AppendMenuItem(
        nint menuShell,
        nint accelGroup,
        string label,
        int kind,
        string? gtkAccel,
        int enabled,
        int isChecked,
        delegate* unmanaged[Cdecl]<nint, void> onClick,
        nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_append_submenu", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint AppendSubmenu(nint menuShell, string label, nint childMenu);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_item_set_enabled")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetMenuItemEnabled(nint itemHandle, int enabled);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_item_set_checked")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetMenuItemChecked(nint itemHandle, int isChecked);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_item_activate")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int ActivateMenuItem(nint itemHandle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_attach_menubar")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void AttachMenuBar(nint windowPeer, nint menuBar);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_menu_popup")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void PopupMenu(nint popupMenu);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_file_chooser_create", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint CreateFileChooser(
        nint ownerWindowPeer,
        string title,
        int action,
        int selectMultiple,
        string? defaultDir,
        string? defaultName,
        string? filterNamesNl,
        string? filterPatternsNl);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_file_chooser_get_filter_count")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int GetFileChooserFilterCount(nint chooserHandle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_file_chooser_run")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int RunFileChooser(nint chooserHandle, byte* outBuf, int outBufLen);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_file_chooser_run_alloc")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int RunFileChooserAlloc(nint chooserHandle, out byte* outPtr);

    [LibraryImport(Lib, EntryPoint = "cails_linux_free")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void NativeFree(void* ptr);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_file_chooser_destroy")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void DestroyFileChooser(nint chooserHandle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_message_dialog_create", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint CreateMessageDialog(
        nint ownerWindowPeer,
        string title,
        string message,
        int kind,
        int buttons);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_message_dialog_run")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int RunMessageDialog(nint dialogHandle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_message_dialog_dismiss_for_test")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int DismissMessageDialogForTest(nint dialogHandle, int responseId);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_clipboard_set_text", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void ClipboardSetText(string utf8Text);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_clipboard_get_text")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int ClipboardGetText(byte* outBuf, int outBufLen);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_clipboard_clear")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void ClipboardClear();

    [LibraryImport(Lib, EntryPoint = "cails_gtk_get_monitors")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int GetMonitors(LinuxMonitorRect* outMonitors, int maxCount);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_watch_theme")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void WatchTheme(delegate* unmanaged[Cdecl]<int, nint, void> cb, nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_set_prefer_dark_theme_for_test")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetPreferDarkThemeForTest(int preferDark);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_enable_file_drop")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void EnableFileDrop(
        nint windowPeer,
        delegate* unmanaged[Cdecl]<byte*, double, double, nint, void> cb,
        nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_simulate_uri_drop", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SimulateUriDrop(nint windowPeer, string uriList, double x, double y);

    [LibraryImport(Lib, EntryPoint = "cails_linux_sni_create", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint SniCreate(
        string id,
        string title,
        string tooltip,
        delegate* unmanaged[Cdecl]<nint, void> clickCb,
        nint userData,
        out int outRegistered);

    [LibraryImport(Lib, EntryPoint = "cails_linux_sni_set_tooltip", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SniSetTooltip(nint sniHandle, string tooltip);

    [LibraryImport(Lib, EntryPoint = "cails_linux_sni_set_icon")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SniSetIcon(nint sniHandle, byte* pngBytes, int pngLen);

    [LibraryImport(Lib, EntryPoint = "cails_linux_sni_set_menu")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SniSetMenu(nint sniHandle, nint popupMenu);

    [LibraryImport(Lib, EntryPoint = "cails_linux_sni_is_registered")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int SniIsRegistered(nint sniHandle);

    [LibraryImport(Lib, EntryPoint = "cails_linux_sni_destroy")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SniDestroy(nint sniHandle);
}
