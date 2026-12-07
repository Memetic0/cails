namespace Cails.Cli.Packaging.Types;

/// <summary>
/// Describes a single OS code-signing or notarization tool invocation using argv-safe argument lists.
/// </summary>
internal sealed record SigningInvocationInfo(
    string FileName,
    IReadOnlyList<string> ArgumentList,
    string DisplayCommand,
    IReadOnlyDictionary<string, string>? ExtraEnvironment = null);
