using System.Runtime.InteropServices;

namespace Cails.Platform.MacOS.Interop;

internal static unsafe partial class MacOSWindowInterop
{
    private const string LibraryName = "cails_macos";

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_create", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint CreateWindow(
        string title,
        int width,
        int height,
        int resizable,
        int frameless,
        int alwaysOnTop,
        int backdropKind,
        int enableDevTools,
        delegate* unmanaged[Cdecl]<nint, byte*, byte*, nint, void> schemeCallback,
        delegate* unmanaged[Cdecl]<nint, byte*, byte*, void> jsMessageCallback,
        delegate* unmanaged[Cdecl]<nint, byte*, int, int> navigateCallback,
        delegate* unmanaged[Cdecl]<nint, int> closingCallback,
        delegate* unmanaged[Cdecl]<nint, void> closedCallback,
        nint userData);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_show")]
    internal static partial void Show(nint handle);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_hide")]
    internal static partial void Hide(nint handle);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_focus")]
    internal static partial void Focus(nint handle);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_center")]
    internal static partial void Center(nint handle);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_set_title", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial void SetTitle(nint handle, string title);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_set_bounds")]
    internal static partial void SetBounds(nint handle, int x, int y, int width, int height);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_set_state")]
    internal static partial void SetState(nint handle, int state);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_set_always_on_top")]
    internal static partial void SetAlwaysOnTop(nint handle, int onTop);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_start_drag")]
    internal static partial void StartDrag(nint handle);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_window_close")]
    internal static partial void Close(nint handle);
}
