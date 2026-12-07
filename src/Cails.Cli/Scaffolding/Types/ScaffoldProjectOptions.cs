namespace Cails.Cli.Scaffolding.Types;

/// <summary>
/// Configuration parameters passed to <see cref="ProjectScaffolder"/> during <c>cails init</c>.
/// </summary>
public sealed record ScaffoldProjectOptions(
    string ProjectName,
    string OutputDirectory,
    TemplateKind Template,
    PackageManagerKind PackageManager,
    string? ApplicationId = null,
    string? CailsRepoRoot = null);
