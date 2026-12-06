using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop;

internal static unsafe partial class DwmInterop
{
    internal const int DwmwaUseImmersiveDarkMode = 20;
    internal const int DwmwaWindowCornerPreference = 33;

    [LibraryImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int DwmSetWindowAttribute(nint hwnd, int dwAttribute, void* pvAttribute, int cbAttribute);

    internal static void SetImmersiveDarkMode(nint hwnd, bool enabled)
    {
        if (hwnd == 0)
        {
            return;
        }

        int value = enabled ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, &value, sizeof(int));
    }
}
