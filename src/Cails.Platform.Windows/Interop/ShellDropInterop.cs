using System.Runtime.InteropServices;
using Cails.Platform.Windows.Interop.Types;

namespace Cails.Platform.Windows.Interop;

internal static unsafe partial class ShellDropInterop
{
    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial void DragAcceptFiles(nint hWnd, [MarshalAs(UnmanagedType.Bool)] bool fAccept);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint DragQueryFileW(nint hDrop, uint iFile, char* lpszFile, uint cch);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DragQueryPoint(nint hDrop, out Win32Point lppt);

    [LibraryImport("shell32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial void DragFinish(nint hDrop);
}
