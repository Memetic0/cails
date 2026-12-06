namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Cancellable event payload raised when a window is about to close.
/// </summary>
public sealed class WindowClosingEventArgs : EventArgs
{
    /// <summary>
    /// Gets or sets a value indicating whether the close operation should be cancelled.
    /// </summary>
    public bool Cancel { get; set; }
}
