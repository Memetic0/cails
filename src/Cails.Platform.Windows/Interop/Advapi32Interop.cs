using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop;

internal static unsafe partial class Advapi32Interop
{
    internal static readonly nint HKeyCurrentUser = unchecked((nint)0x80000001u);
    internal static readonly nint HKeyLocalMachine = unchecked((nint)0x80000002u);
    internal const uint RrfRtRegSz = 0x00000002;
    internal const uint RrfRtRegDword = 0x00000010;

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial int RegGetValueW(
        nint hkey,
        string lpSubKey,
        string lpValue,
        uint dwFlags,
        out uint pdwType,
        void* pvData,
        ref uint pcbData);

    internal static bool TryReadDword(nint rootKey, string subKey, string valueName, out uint value)
    {
        value = 0;
        if (!OperatingSystem.IsWindows()) { return false; }

        uint data = 0;
        uint size = sizeof(uint);
        var rc = RegGetValueW(rootKey, subKey, valueName, RrfRtRegDword, out _, &data, ref size);
        if (rc != 0) { return false; }
        value = data;
        return true;
    }

    internal static string? TryReadString(nint rootKey, string subKey, string valueName)
    {
        if (!OperatingSystem.IsWindows()) { return null; }

        uint size = 0;
        if (RegGetValueW(rootKey, subKey, valueName, RrfRtRegSz, out _, null, ref size) != 0 || size < 2)
        {
            return null;
        }

        var charCount = (int)(size / sizeof(char));
        var buffer = new char[charCount];
        fixed (char* ptr = buffer)
        {
            if (RegGetValueW(rootKey, subKey, valueName, RrfRtRegSz, out _, ptr, ref size) != 0)
            {
                return null;
            }
        }

        var len = Array.IndexOf(buffer, '\0');
        return len >= 0 ? new string(buffer, 0, len) : new string(buffer);
    }
}
