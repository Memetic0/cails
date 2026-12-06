namespace Cails.Platform.Abstractions.Dialogs.Types;

/// <summary>
/// Configuration options for a native modal message box.
/// </summary>
/// <param name="Title">Dialog window title.</param>
/// <param name="Message">Primary message body.</param>
/// <param name="Kind">Severity icon kind.</param>
/// <param name="Buttons">Displayed button combination.</param>
public sealed record MessageDialogOptions(
    string Title,
    string Message,
    MessageDialogKind Kind = MessageDialogKind.Info,
    MessageDialogButtons Buttons = MessageDialogButtons.Ok);
