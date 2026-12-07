using System.Text.Json;
using Cails.Cli.Doctor;
using Cails.Cli.Doctor.Types;
using Cails.Cli.Manifest.Serialization;
using Cails.Cli.Parsing;
using Cails.Cli.Parsing.Types;

namespace Cails.Cli.Commands;

/// <summary>
/// Implements <c>cails doctor [--json]</c> environment diagnostics.
/// </summary>
public sealed class DoctorCommand : ICliCommand
{
    private readonly EnvironmentDoctor _doctor;

    /// <summary>Initializes a new instance of the <see cref="DoctorCommand"/> class.</summary>
    public DoctorCommand(EnvironmentDoctor? doctor = null)
    {
        _doctor = doctor ?? new EnvironmentDoctor();
    }

    /// <inheritdoc />
    public string Name => "doctor";

    /// <inheritdoc />
    public string Description => "Probe .NET 10 SDK, Node/pnpm/bun, and OS WebView prerequisites.";

    /// <inheritdoc />
    public async Task<int> ExecuteAsync(CliCommandOptions options, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var report = await _doctor.RunAsync(ct).ConfigureAwait(false);
        if (options.HasFlag("json"))
        {
            var json = JsonSerializer.Serialize(report, CailsManifestJsonContext.Default.DoctorReportInfo);
            await stdout.WriteLineAsync(json).ConfigureAwait(false);
            return report.Healthy ? 0 : 1;
        }

        await stdout.WriteLineAsync($"Cails Doctor ({report.Os}/{report.Architecture})").ConfigureAwait(false);
        foreach (var check in report.Checks)
        {
            var tag = check.Status switch
            {
                DoctorCheckStatus.Ok => "[OK]  ",
                DoctorCheckStatus.Warn => "[WARN]",
                _ => "[ERR] ",
            };

            await stdout.WriteLineAsync($"  {tag} {check.Name}: {check.Message}").ConfigureAwait(false);
            if (check.Status != DoctorCheckStatus.Ok && !string.IsNullOrWhiteSpace(check.InstallHint))
            {
                await stdout.WriteLineAsync($"         Hint: {check.InstallHint}").ConfigureAwait(false);
            }
        }

        return report.Healthy ? 0 : 1;
    }
}
