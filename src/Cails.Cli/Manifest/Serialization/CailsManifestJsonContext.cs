using System.Text.Json;
using System.Text.Json.Serialization;
using Cails.Cli.Doctor.Types;

namespace Cails.Cli.Manifest.Serialization;

/// <summary>
/// Source-generated System.Text.Json serializer context for <c>cails.json</c> manifests and <c>cails doctor --json</c>.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CailsProjectManifest))]
[JsonSerializable(typeof(DoctorReportInfo))]
public sealed partial class CailsManifestJsonContext : JsonSerializerContext;
