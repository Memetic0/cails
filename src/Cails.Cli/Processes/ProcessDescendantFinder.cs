using System.Diagnostics;
using System.Globalization;

namespace Cails.Cli.Processes;

/// <summary>
/// Discovers and terminates descendant OS process identifiers so supervised trees leave zero orphans.
/// </summary>
internal static class ProcessDescendantFinder
{
    public static List<int> CollectDescendantPids(int rootPid)
    {
        var order = new List<int>();
        if (!OperatingSystem.IsLinux() || !Directory.Exists("/proc"))
        {
            return order;
        }

        var childrenByPpid = BuildLinuxParentMap();
        var visited = new HashSet<int> { rootPid };
        var queue = new Queue<int>();
        queue.Enqueue(rootPid);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!childrenByPpid.TryGetValue(current, out var kids))
            {
                continue;
            }

            foreach (var childPid in kids)
            {
                if (visited.Add(childPid))
                {
                    order.Add(childPid);
                    queue.Enqueue(childPid);
                }
            }
        }

        return order;
    }

    public static void TryKillPid(int pid)
    {
        try
        {
            using var proc = Process.GetProcessById(pid);
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
            }
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private static Dictionary<int, List<int>> BuildLinuxParentMap()
    {
        var map = new Dictionary<int, List<int>>();
        foreach (var entry in Directory.EnumerateDirectories("/proc"))
        {
            var name = Path.GetFileName(entry);
            if (!int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pid))
            {
                continue;
            }

            var statPath = Path.Combine(entry, "stat");
            if (!TryReadParentPid(statPath, out var ppid))
            {
                continue;
            }

            if (!map.TryGetValue(ppid, out var list))
            {
                list = [];
                map[ppid] = list;
            }

            list.Add(pid);
        }

        return map;
    }

    private static bool TryReadParentPid(string statPath, out int ppid)
    {
        ppid = 0;
        try
        {
            var stat = File.ReadAllText(statPath);
            var rparen = stat.LastIndexOf(')');
            if (rparen < 0 || rparen + 2 >= stat.Length)
            {
                return false;
            }

            var fields = stat[(rparen + 2)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return fields.Length >= 2
                && int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ppid);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
