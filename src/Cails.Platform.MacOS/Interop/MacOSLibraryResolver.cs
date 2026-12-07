using System.Reflection;
using System.Runtime.InteropServices;

namespace Cails.Platform.MacOS.Interop;

internal static class MacOSLibraryResolver
{
    private const string LibraryName = "cails_macos";
    private static int _registered;

    internal static void EnsureRegistered()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
        {
            return;
        }

        NativeLibrary.SetDllImportResolver(typeof(MacOSLibraryResolver).Assembly, Resolve);
    }

    internal static nint Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, LibraryName, StringComparison.Ordinal))
        {
            return 0;
        }

        var localCandidate = Path.Combine(AppContext.BaseDirectory, "libcails_macos.dylib");
        if (File.Exists(localCandidate) && NativeLibrary.TryLoad(localCandidate, out var handle))
        {
            return handle;
        }

        var ridCandidate = Path.Combine(
            AppContext.BaseDirectory,
            "runtimes",
            RuntimeInformation.RuntimeIdentifier,
            "native",
            "libcails_macos.dylib");
        if (File.Exists(ridCandidate) && NativeLibrary.TryLoad(ridCandidate, out handle))
        {
            return handle;
        }

        const DllImportSearchPath safePaths =
            DllImportSearchPath.ApplicationDirectory
            | DllImportSearchPath.AssemblyDirectory
            | DllImportSearchPath.SafeDirectories;
        return NativeLibrary.TryLoad(libraryName, assembly, safePaths, out handle) ? handle : 0;
    }
}
