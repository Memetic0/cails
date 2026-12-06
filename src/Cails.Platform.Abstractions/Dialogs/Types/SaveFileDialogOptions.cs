namespace Cails.Platform.Abstractions.Dialogs.Types;

/// <summary>
/// Configuration options for opening a native file save dialog.
/// </summary>
/// <param name="Title">Optional dialog title.</param>
/// <param name="DefaultDirectory">Optional initial directory path.</param>
/// <param name="DefaultFileName">Optional suggested file name.</param>
/// <param name="Filters">Optional file extension filters.</param>
public sealed record SaveFileDialogOptions(
    string? Title = null,
    string? DefaultDirectory = null,
    string? DefaultFileName = null,
    IReadOnlyList<FileDialogFilter>? Filters = null);
