using System.Runtime.InteropServices;

namespace Cails.Platform.Linux.Interop;

internal static unsafe partial class LinuxGtkInterop
{
    private const string Lib = "cails_linux";

    [LibraryImport(Lib, EntryPoint = "cails_gtk_try_init")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int TryInit();

    [LibraryImport(Lib, EntryPoint = "cails_gtk_run_loop")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void RunLoop();

    [LibraryImport(Lib, EntryPoint = "cails_gtk_quit_loop")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void QuitLoop();

    [LibraryImport(Lib, EntryPoint = "cails_gtk_post_idle")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void PostIdle(
        delegate* unmanaged[Cdecl]<nint, void> callback,
        delegate* unmanaged[Cdecl]<nint, void> destroyCallback,
        nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_is_dark_theme")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int IsDarkTheme();

    [LibraryImport(Lib, EntryPoint = "cails_gtk_get_primary_screen")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int GetPrimaryScreen(out int x, out int y, out int w, out int h, out double scale);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_create", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint CreateWindow(
        nint wkContext,
        string title,
        int width,
        int height,
        int minW,
        int minH,
        int maxW,
        int maxH,
        int resizable,
        int frameless,
        int alwaysOnTop,
        int enableDevTools,
        delegate* unmanaged[Cdecl]<nint, byte*, byte*, void> msgCb,
        delegate* unmanaged[Cdecl]<nint, byte*, int, int> navCb,
        delegate* unmanaged[Cdecl]<nint, int> closingCb,
        delegate* unmanaged[Cdecl]<nint, void> closedCb,
        nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_show")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Show(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_hide")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Hide(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_focus")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Focus(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_center")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Center(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_set_title", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetTitle(nint handle, string title);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_set_bounds")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetBounds(nint handle, int x, int y, int w, int h);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_get_bounds")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void GetBounds(nint handle, out int x, out int y, out int w, out int h);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_set_state")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetState(nint handle, int state);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_set_keep_above")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetKeepAbove(nint handle, int keepAbove);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_begin_move_drag")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void BeginMoveDrag(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_close")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Close(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_set_event_callback")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void SetWindowEventCallback(
        nint handle,
        delegate* unmanaged[Cdecl]<nint, int, int, int, int, int, void> eventCb);
}
