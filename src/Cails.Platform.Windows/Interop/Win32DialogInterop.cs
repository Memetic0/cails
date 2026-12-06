using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop;

internal static partial class Win32DialogInterop
{
    internal const int IdOk = 1;
    internal const int IdYes = 6;

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int MessageBoxW(nint hWnd, string text, string caption, uint type);
}
