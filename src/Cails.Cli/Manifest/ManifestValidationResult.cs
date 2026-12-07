namespace Cails.Cli.Manifest;

/// <summary>
/// Outcome of loading and validating a <c>cails.json</c> project manifest.
/// </summary>
public sealed class ManifestValidationResult
{
    /// <summary>Initializes a new instance of the <see cref="ManifestValidationResult"/> class.</summary>
    public ManifestValidationResult(
        string manifestPath,
        CailsProjectManifest? manifest,
        IReadOnlyList<string> errors)
    {
        ManifestPath = manifestPath ?? throw new ArgumentNullException(nameof(manifestPath));
        Manifest = manifest;
        Errors = errors ?? throw new ArgumentNullException(nameof(errors));
    }

    /// <summary>Gets the resolved absolute path to <c>cails.json</c>.</summary>
    public string ManifestPath { get; }

    /// <summary>Gets the directory containing <c>cails.json</c>.</summary>
    public string ProjectRoot => Path.GetDirectoryName(ManifestPath) ?? string.Empty;

    /// <summary>Gets the deserialized manifest when <see cref="IsValid"/> is <see langword="true"/>.</summary>
    public CailsProjectManifest? Manifest { get; }

    /// <summary>Gets human-friendly validation or parse error messages.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Gets a value indicating whether the manifest parsed and passed schema validation.</summary>
    public bool IsValid => Manifest is not null && Errors.Count == 0;
}
