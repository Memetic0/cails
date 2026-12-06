using System.Reflection;
using System.Runtime.InteropServices;

namespace Cails.Platform.Linux.Interop;

internal static class LinuxLibraryResolver
{
    private const string LibraryName = "cails_linux";
    private static int _registered;

    internal static void EnsureRegistered()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
        {
            return;
        }

        NativeLibrary.SetDllImportResolver(typeof(LinuxLibraryResolver).Assembly, Resolve);
    }

    private static nint Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, LibraryName, StringComparison.Ordinal))
        {
            return 0;
        }

        var localCandidate = Path.Combine(AppContext.BaseDirectory, "libcails_linux.so");
        if (File.Exists(localCandidate) && NativeLibrary.TryLoad(localCandidate, out var handle))
        {
            return handle;
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var artifactCandidate = Path.Combine(dir.FullName, "artifacts", "native", "linux", "libcails_linux.so");
            if (File.Exists(artifactCandidate) && NativeLibrary.TryLoad(artifactCandidate, out handle))
            {
                return handle;
            }

            dir = dir.Parent;
        }

        return 0;
    }
}
