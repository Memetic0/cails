namespace Cails.Platform.Abstractions.Dialogs.Types;

/// <summary>
/// Severity icon kind for a native message dialog.
/// </summary>
public enum MessageDialogKind
{
    /// <summary>
    /// Informational message icon.
    /// </summary>
    Info = 0,

    /// <summary>
    /// Warning message icon.
    /// </summary>
    Warning = 1,

    /// <summary>
    /// Error message icon.
    /// </summary>
    Error = 2,

    /// <summary>
    /// Confirmation question icon.
    /// </summary>
    Question = 3,
}
