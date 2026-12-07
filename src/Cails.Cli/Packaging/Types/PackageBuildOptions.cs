namespace Cails.Cli.Packaging.Types;

/// <summary>
/// Input parameters describing how <c>cails package</c> wraps a compiled binary into an OS bundle or installer.
/// </summary>
public sealed record PackageBuildOptions(
    string ProjectName,
    string Slug,
    string ApplicationId,
    string Version,
    string Description,
    string BinaryPath,
    string OutputDirectory,
    PackageFormat Format,
    string Architecture = "x64",
    string? IconPath = null);
