using System.Globalization;

namespace Cails.Conformance.Tests.Harness;

internal static class ProcessSocketInspector
{
    public static int CountCurrentProcessListeningTcpSockets()
    {
        if (!OperatingSystem.IsLinux())
        {
            return 0;
        }

        var ownedInodes = new HashSet<string>(StringComparer.Ordinal);
        const string fdDir = "/proc/self/fd";
        if (Directory.Exists(fdDir))
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(fdDir))
            {
                try
                {
                    var target = File.ResolveLinkTarget(entry, returnFinalTarget: false)?.FullName;
                    if (target is null) { continue; }
                    var idx = target.IndexOf("socket:[", StringComparison.Ordinal);
                    if (idx >= 0)
                    {
                        var start = idx + "socket:[".Length;
                        var end = target.IndexOf(']', start);
                        if (end > start)
                        {
                            ownedInodes.Add(target[start..end]);
                        }
                    }
                }
                catch
                {
                    // Ignore transient FDs closing while enumerating.
                }
            }
        }

        return CountListeningInProcTable("/proc/net/tcp", ownedInodes)
            + CountListeningInProcTable("/proc/net/tcp6", ownedInodes);
    }

    private static int CountListeningInProcTable(string procPath, HashSet<string> ownedInodes)
    {
        if (!File.Exists(procPath)) { return 0; }
        var count = 0;
        foreach (var line in File.ReadLines(procPath).Skip(1))
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // Column 3 = st ("0A" == TCP_LISTEN), Column 9 = inode
            if (parts.Length >= 10 && string.Equals(parts[3], "0A", StringComparison.OrdinalIgnoreCase))
            {
                if (ownedInodes.Contains(parts[9]))
                {
                    count++;
                }
            }
        }

        return count;
    }
}
