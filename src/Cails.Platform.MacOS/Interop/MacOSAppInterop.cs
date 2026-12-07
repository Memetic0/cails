using System.Runtime.InteropServices;

namespace Cails.Platform.MacOS.Interop;

internal static unsafe partial class MacOSAppInterop
{
    private const string LibraryName = "cails_macos";

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_app_init")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int Init();

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_app_run")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Run();

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_app_stop")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Stop();

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_dispatch_async")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void DispatchAsync(delegate* unmanaged[Cdecl]<nint, void> callback, nint userData);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_is_dark_theme")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int IsDarkTheme();

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_get_primary_screen")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int GetPrimaryScreen(out int x, out int y, out int width, out int height, out double scale);
}
