namespace Cails.Platform.Abstractions.Dialogs.Types;

/// <summary>
/// Configuration options for opening a native file or folder selection dialog.
/// </summary>
/// <param name="Title">Optional dialog title.</param>
/// <param name="DefaultDirectory">Optional initial directory path.</param>
/// <param name="AllowMultiple">Whether multiple files may be selected.</param>
/// <param name="SelectDirectories">Whether folders are selected instead of files.</param>
/// <param name="Filters">Optional file extension filters.</param>
public sealed record OpenFileDialogOptions(
    string? Title = null,
    string? DefaultDirectory = null,
    bool AllowMultiple = false,
    bool SelectDirectories = false,
    IReadOnlyList<FileDialogFilter>? Filters = null);
