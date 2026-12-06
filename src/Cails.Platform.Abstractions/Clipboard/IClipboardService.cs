namespace Cails.Platform.Abstractions.Clipboard;

/// <summary>
/// Native operating system clipboard access contract.
/// </summary>
public interface IClipboardService
{
    /// <summary>
    /// Reads plain UTF-8 text from the OS clipboard, or returns <see langword="null"/> if no text is present.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<string?> GetTextAsync(CancellationToken ct = default);

    /// <summary>
    /// Writes plain UTF-8 text to the OS clipboard.
    /// </summary>
    /// <param name="text">The text to place on the clipboard.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask SetTextAsync(string text, CancellationToken ct = default);

    /// <summary>
    /// Clears the OS clipboard contents.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    ValueTask ClearAsync(CancellationToken ct = default);
}
