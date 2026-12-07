using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Cails.Cli.Doctor.Types;

namespace Cails.Cli.Doctor;

/// <summary>
/// Default <see cref="IDoctorProbeRunner"/> invoking real OS executables on the current machine.
/// </summary>
public sealed class SystemDoctorProbeRunner : IDoctorProbeRunner
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(10);

    /// <inheritdoc />
    public OSPlatform Platform
        => OperatingSystem.IsWindows() ? OSPlatform.Windows
            : OperatingSystem.IsMacOS() ? OSPlatform.OSX
            : OSPlatform.Linux;

    /// <inheritdoc />
    public string Architecture => RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    /// <inheritdoc />
    public async Task<ProbeOutputInfo> RunAsync(string fileName, string arguments, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var psi = new ProcessStartInfo(fileName, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        try
        {
            using var process = Process.Start(psi);
            if (process is null)
            {
                return new ProbeOutputInfo(false, -1, string.Empty, "Process failed to start.");
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(ProbeTimeout);

            var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);

            var stdout = (await stdoutTask.ConfigureAwait(false)).Trim();
            var stderr = (await stderrTask.ConfigureAwait(false)).Trim();
            return new ProbeOutputInfo(true, process.ExitCode, stdout, stderr);
        }
        catch (Win32Exception ex)
        {
            return new ProbeOutputInfo(false, -1, string.Empty, ex.Message);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ProbeOutputInfo(true, -1, string.Empty, $"Probe '{fileName}' timed out.");
        }
    }
}
