using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop;

internal static partial class Win32MenuInterop
{
    internal const uint MfString = 0x0000;
    internal const uint MfSeparator = 0x0800;
    internal const uint MfPopup = 0x0010;
    internal const uint MfChecked = 0x0008;
    internal const uint MfUnchecked = 0x0000;
    internal const uint MfEnabled = 0x0000;
    internal const uint MfGrayed = 0x0001;
    internal const uint MfByCommand = 0x0000;
    internal const uint TpmRightButton = 0x0002;

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial nint CreateMenu();

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AppendMenuW(nint hMenu, uint uFlags, nuint uIdNewItem, string? lpNewItem);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int EnableMenuItem(nint hMenu, uint uIdEnableItem, uint uEnable);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint CheckMenuItem(nint hMenu, uint uIdCheckItem, uint uCheck);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetMenu(nint hWnd, nint hMenu);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TrackPopupMenu(nint hMenu, uint uFlags, int x, int y, int nReserved, nint hWnd, nint prcRect);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyMenu(nint hMenu);
}
