using System.ComponentModel;
using System.Diagnostics;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Executes external OS packaging tools with argv-safe arguments, concurrent stdout/stderr draining,
/// bounded timeouts, and distinction between missing tools and non-zero tool failures.
/// </summary>
public static class PackagingToolRunner
{
    /// <summary>Runs <paramref name="fileName"/> with <paramref name="arguments"/> in <paramref name="workingDirectory"/>.</summary>
    public static PackagingToolInfo Run(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(arguments);

        var psi = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        if (environment is not null)
        {
            foreach (var (k, v) in environment)
            {
                psi.Environment[k] = v;
            }
        }

        Process? proc;
        try
        {
            proc = Process.Start(psi);
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException)
        {
            return new PackagingToolInfo(ToolFound: false, ExitCode: -1, TimedOut: false, string.Empty, ex.Message);
        }

        if (proc is null)
        {
            return new PackagingToolInfo(ToolFound: false, ExitCode: -1, TimedOut: false, string.Empty, $"Failed to start '{fileName}'.");
        }

        using (proc)
        {
            var outTask = proc.StandardOutput.ReadToEndAsync();
            var errTask = proc.StandardError.ReadToEndAsync();

            using var cts = new CancellationTokenSource(timeout);
            var timedOut = false;
            try
            {
                proc.WaitForExitAsync(cts.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                timedOut = true;
                try { proc.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
            }

            var stdout = WaitOutputBestEffort(outTask);
            var stderr = WaitOutputBestEffort(errTask);
            var exitCode = timedOut ? -1 : proc.ExitCode;
            return new PackagingToolInfo(ToolFound: true, exitCode, timedOut, stdout, stderr);
        }
    }

    /// <summary>Formats a concise diagnostic error message when an installed tool fails or times out.</summary>
    public static string FormatFailure(string toolName, PackagingToolInfo result)
    {
        var detail = !string.IsNullOrWhiteSpace(result.StdErr) ? result.StdErr.Trim() : result.StdOut.Trim();
        return result.TimedOut
            ? $"Packaging tool '{toolName}' timed out. {detail}".Trim()
            : $"Packaging tool '{toolName}' exited with code {result.ExitCode}. {detail}".Trim();
    }

    private static string WaitOutputBestEffort(Task<string> task)
    {
        try
        {
            return task.Wait(TimeSpan.FromSeconds(5)) ? task.Result : string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }
}
