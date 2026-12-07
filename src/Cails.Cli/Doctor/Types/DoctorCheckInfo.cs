using System.Text.Json.Serialization;

namespace Cails.Cli.Doctor.Types;

/// <summary>
/// Structured diagnostic result for a single toolchain or OS runtime prerequisite.
/// </summary>
public sealed record DoctorCheckInfo(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("status")] DoctorCheckStatus Status,
    [property: JsonPropertyName("required")] bool Required,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("installHint")] string? InstallHint = null);
