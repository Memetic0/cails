using System.Runtime.InteropServices;
using Cails.Cli.Doctor.Types;

namespace Cails.Cli.Doctor;

/// <summary>
/// Abstraction over OS detection and external CLI tool probing for testable <c>cails doctor</c> diagnostics.
/// </summary>
public interface IDoctorProbeRunner
{
    /// <summary>Gets the target OS platform being diagnosed.</summary>
    OSPlatform Platform { get; }

    /// <summary>Gets the CPU architecture label (e.g., <c>x64</c>, <c>arm64</c>).</summary>
    string Architecture { get; }

    /// <summary>Executes <paramref name="fileName"/> with <paramref name="arguments"/> and captures stdout/stderr.</summary>
    Task<ProbeOutputInfo> RunAsync(string fileName, string arguments, CancellationToken ct);
}
