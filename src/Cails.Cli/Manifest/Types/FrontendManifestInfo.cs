using System.Text.Json.Serialization;

namespace Cails.Cli.Manifest.Types;

/// <summary>
/// Frontend workspace, toolchain, and binding generation settings declared inside <c>cails.json</c>.
/// </summary>
public sealed class FrontendManifestInfo
{
    /// <summary>Gets or sets the relative path to the frontend workspace directory.</summary>
    [JsonPropertyName("dir")]
    public string Dir { get; set; } = "frontend";

    /// <summary>Gets or sets the optional template identifier used to scaffold the frontend.</summary>
    [JsonPropertyName("template")]
    public string? Template { get; set; }

    /// <summary>Gets or sets the package manager (<c>npm</c>, <c>pnpm</c>, <c>bun</c>, or <c>yarn</c>).</summary>
    [JsonPropertyName("packageManager")]
    public string PackageManager { get; set; } = "pnpm";

    /// <summary>Gets or sets the command used to install frontend dependencies.</summary>
    [JsonPropertyName("installCommand")]
    public string? InstallCommand { get; set; }

    /// <summary>Gets or sets the command used to create a production frontend bundle.</summary>
    [JsonPropertyName("buildCommand")]
    public string BuildCommand { get; set; } = string.Empty;

    /// <summary>Gets or sets the command used to launch the frontend HMR dev server (supporting <c>{port}</c>).</summary>
    [JsonPropertyName("devCommand")]
    public string DevCommand { get; set; } = string.Empty;

    /// <summary>Gets or sets the relative path where production static assets are emitted.</summary>
    [JsonPropertyName("distDir")]
    public string DistDir { get; set; } = "frontend/dist";

    /// <summary>Gets or sets the relative path where generated TypeScript and <c>.proto</c> bindings are written.</summary>
    [JsonPropertyName("bindingsOutDir")]
    public string BindingsOutDir { get; set; } = "frontend/src/bindings";
}
