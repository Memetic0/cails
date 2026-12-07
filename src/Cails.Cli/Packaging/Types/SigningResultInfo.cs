namespace Cails.Cli.Packaging.Types;

/// <summary>
/// Outcome of running or dry-running OS code-signing and notarization hooks with secrets redacted.
/// </summary>
public sealed record SigningResultInfo(
    bool Succeeded,
    int ExitCode,
    IReadOnlyList<string> RedactedCommands,
    string RedactedOutput);
