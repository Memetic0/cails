using System.Text.Json.Serialization;
using Cails.Cli.Manifest.Types;

namespace Cails.Cli.Manifest;

/// <summary>
/// Root project manifest model deserialized from <c>cails.json</c>.
/// </summary>
public sealed class CailsProjectManifest
{
    /// <summary>Default schema URL referenced by generated <c>cails.json</c> files.</summary>
    public const string SchemaUrl = "https://cails.e2e.one/schemas/cails.v1.json";

    /// <summary>Gets or sets the optional JSON Schema URI.</summary>
    [JsonPropertyName("$schema")]
    public string? Schema { get; set; } = SchemaUrl;

    /// <summary>Gets or sets the human-readable project name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the reverse-DNS application identifier (e.g., <c>com.example.myapp</c>).</summary>
    [JsonPropertyName("identifier")]
    public string Identifier { get; set; } = string.Empty;

    /// <summary>Gets or sets the semantic application version string.</summary>
    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0.0";

    /// <summary>Gets or sets the backend .NET project settings.</summary>
    [JsonPropertyName("backend")]
    public BackendManifestInfo? Backend { get; set; }

    /// <summary>Gets or sets the frontend toolchain and bindings settings.</summary>
    [JsonPropertyName("frontend")]
    public FrontendManifestInfo? Frontend { get; set; }
}
