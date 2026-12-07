namespace Cails.Cli.Packaging.Types;

/// <summary>
/// Captures the execution result of an external OS packaging tool (e.g., <c>makensis</c>, <c>hdiutil</c>, <c>appimagetool</c>, <c>makeappx</c>).
/// </summary>
public sealed record PackagingToolInfo(
    bool ToolFound,
    int ExitCode,
    bool TimedOut,
    string StdOut,
    string StdErr);
