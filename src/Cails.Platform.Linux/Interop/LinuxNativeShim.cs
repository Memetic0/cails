using System.Runtime.InteropServices;

namespace Cails.Platform.Linux.Interop;

/// <summary>
/// Linux (GTK 3 + WebKit2GTK 4.1) native shim P/Invoke boundary (implemented in Phase 3).
/// </summary>
public static partial class LinuxNativeShim
{
    public const string BackendName = "Linux.WebKit2GTK";

    public static int GetAbiVersion() => NativeGetAbiVersion();

    public static int Ping(int value) => NativePing(value);

    [LibraryImport("__Internal", EntryPoint = "cails_native_abi_version")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int NativeGetAbiVersion();

    [LibraryImport("__Internal", EntryPoint = "cails_native_ping")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int NativePing(int value);
}
