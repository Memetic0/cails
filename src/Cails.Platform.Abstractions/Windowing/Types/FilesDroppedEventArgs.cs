namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Event payload raised when OS files are dragged and dropped onto a window.
/// </summary>
public sealed class FilesDroppedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FilesDroppedEventArgs"/> class.
    /// </summary>
    /// <param name="paths">Verified absolute filesystem paths dropped onto the window.</param>
    /// <param name="x">Horizontal drop coordinate relative to the window client area.</param>
    /// <param name="y">Vertical drop coordinate relative to the window client area.</param>
    public FilesDroppedEventArgs(IReadOnlyList<string> paths, double x, double y)
    {
        Paths = paths ?? throw new ArgumentNullException(nameof(paths));
        X = x;
        Y = y;
    }

    /// <summary>
    /// Gets the dropped file paths.
    /// </summary>
    public IReadOnlyList<string> Paths { get; }

    /// <summary>
    /// Gets the horizontal client-area coordinate of the drop.
    /// </summary>
    public double X { get; }

    /// <summary>
    /// Gets the vertical client-area coordinate of the drop.
    /// </summary>
    public double Y { get; }
}
