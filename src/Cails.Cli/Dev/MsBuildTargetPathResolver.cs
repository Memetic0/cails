using System.Diagnostics;

namespace Cails.Cli.Dev;

/// <summary>
/// Resolves a project's built Debug assembly path via MSBuild <c>-getProperty:TargetPath</c>,
/// supporting both standard <c>bin/</c> layouts and <c>&lt;UseArtifactsOutput&gt;true&lt;/UseArtifactsOutput&gt;</c>.
/// </summary>
internal static class MsBuildTargetPathResolver
{
    public static async Task<string> ResolveAsync(string csprojPath, string projectDir, string assemblyName, CancellationToken ct)
    {
        var queried = await TryQueryTargetPathAsync(csprojPath, projectDir, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(queried) && File.Exists(queried))
        {
            return queried;
        }

        var standard = Path.Combine(projectDir, "bin", "Debug", "net10.0", $"{assemblyName}.dll");
        if (File.Exists(standard)) { return standard; }

        var binDir = Path.Combine(projectDir, "bin");
        if (!Directory.Exists(binDir)) { return queried ?? standard; }
        return Directory.EnumerateFiles(binDir, $"{assemblyName}.dll", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault() ?? queried ?? standard;
    }

    private static async Task<string?> TryQueryTargetPathAsync(string csprojPath, string projectDir, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = projectDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("msbuild");
            psi.ArgumentList.Add(csprojPath);
            psi.ArgumentList.Add("-nologo");
            psi.ArgumentList.Add("-p:Configuration=Debug");
            psi.ArgumentList.Add("-getProperty:TargetPath");

            using var proc = Process.Start(psi);
            if (proc is null) { return null; }
            var outTask = proc.StandardOutput.ReadToEndAsync(ct);
            var errTask = proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct).ConfigureAwait(false);
            _ = await errTask.ConfigureAwait(false);
            if (proc.ExitCode != 0) { return null; }
            var line = (await outTask.ConfigureAwait(false)).Trim();
            return string.IsNullOrWhiteSpace(line) ? null : Path.GetFullPath(line);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            return null;
        }
    }
}
