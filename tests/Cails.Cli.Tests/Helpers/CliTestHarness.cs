using System.Diagnostics;

namespace Cails.Cli.Tests.Helpers;

internal static class CliTestHarness
{
    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Cails.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Cails.sln root directory.");
    }

    public static string CreateTempDir(string prefix)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    public static void DeleteDirBestEffort(string path)
    {
        if (!Directory.Exists(path)) { return; }
        try { Directory.Delete(path, recursive: true); }
        catch (IOException) { }
    }

    public static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessAsync(
        string fileName,
        string arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? env = null,
        int timeoutMs = 120_000)
    {
        var psi = new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        if (env is not null)
        {
            foreach (var (k, v) in env) { psi.Environment[k] = v; }
        }

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start '{fileName}'.");
        using var cts = new CancellationTokenSource(timeoutMs);
        var outTask = proc.StandardOutput.ReadToEndAsync(cts.Token);
        var errTask = proc.StandardError.ReadToEndAsync(cts.Token);
        await proc.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        return (proc.ExitCode, await outTask.ConfigureAwait(false), await errTask.ConfigureAwait(false));
    }

    public static Dictionary<string, string> CreateOfflineBunEnvironment()
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        const string warmBunInstall = "/tmp/cails-bun-install";
        if (Directory.Exists(Path.Combine(warmBunInstall, "install", "cache")))
        {
            Directory.CreateDirectory("/tmp/cails-bun-tmp");
            env["BUN_INSTALL"] = warmBunInstall;
            env["BUN_TMPDIR"] = "/tmp/cails-bun-tmp";
        }

        return env;
    }

    public static bool HasOfflineBunCache()
        => Directory.Exists("/tmp/cails-bun-install/install/cache");

    public static string BuildNuGetConfigArg()
    {
        var cfg = Environment.GetEnvironmentVariable("CAILS_NUGET_CONFIG");
        if (string.IsNullOrWhiteSpace(cfg) && File.Exists("/tmp/cails-sandbox-nuget.config"))
        {
            cfg = "/tmp/cails-sandbox-nuget.config";
        }

        return !string.IsNullOrWhiteSpace(cfg) && File.Exists(cfg) ? $" --configfile \"{cfg}\"" : string.Empty;
    }
}
