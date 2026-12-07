using System.Text.Json.Serialization;

namespace Cails.Cli.Manifest.Types;

/// <summary>
/// Backend .NET project settings declared inside <c>cails.json</c>.
/// </summary>
public sealed class BackendManifestInfo
{
    /// <summary>Gets or sets the relative path to the backend <c>.csproj</c> file.</summary>
    [JsonPropertyName("project")]
    public string Project { get; set; } = string.Empty;

    /// <summary>Gets or sets whether NativeAOT publishing is enabled by default for <c>cails build</c>.</summary>
    [JsonPropertyName("aot")]
    public bool Aot { get; set; } = true;
}
