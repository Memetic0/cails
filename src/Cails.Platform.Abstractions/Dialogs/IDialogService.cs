using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;

namespace Cails.Platform.Abstractions.Dialogs;

/// <summary>
/// Native OS file picker and message dialog service contract.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Shows a native open file or folder selection dialog.
    /// </summary>
    /// <param name="options">Dialog configuration options.</param>
    /// <param name="owner">Optional parent window for modal anchoring.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<IReadOnlyList<string>> OpenFileAsync(
        OpenFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default);

    /// <summary>
    /// Shows a native save file dialog and returns the selected path, or <see langword="null"/> if cancelled.
    /// </summary>
    /// <param name="options">Dialog configuration options.</param>
    /// <param name="owner">Optional parent window for modal anchoring.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<string?> SaveFileAsync(
        SaveFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default);

    /// <summary>
    /// Shows a native message dialog and returns <see langword="true"/> when confirmed (OK/Yes).
    /// </summary>
    /// <param name="options">Message dialog options.</param>
    /// <param name="owner">Optional parent window for modal anchoring.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<bool> ShowMessageAsync(
        MessageDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default);
}
