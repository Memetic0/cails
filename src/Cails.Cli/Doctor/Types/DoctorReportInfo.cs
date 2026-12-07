using System.Text.Json.Serialization;

namespace Cails.Cli.Doctor.Types;

/// <summary>
/// Structured environment diagnostics payload emitted by <c>cails doctor --json</c>.
/// </summary>
public sealed record DoctorReportInfo(
    [property: JsonPropertyName("os")] string Os,
    [property: JsonPropertyName("architecture")] string Architecture,
    [property: JsonPropertyName("healthy")] bool Healthy,
    [property: JsonPropertyName("checks")] IReadOnlyList<DoctorCheckInfo> Checks);
