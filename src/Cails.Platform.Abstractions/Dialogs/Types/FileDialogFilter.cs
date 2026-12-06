namespace Cails.Platform.Abstractions.Dialogs.Types;

/// <summary>
/// Describes a file type filter in native open/save file dialogs.
/// </summary>
/// <param name="DisplayName">Human-readable filter description (e.g., "Markdown Files").</param>
/// <param name="Extensions">File extensions without leading dots (e.g., <c>["md", "txt"]</c>).</param>
public sealed record FileDialogFilter(string DisplayName, IReadOnlyList<string> Extensions);
