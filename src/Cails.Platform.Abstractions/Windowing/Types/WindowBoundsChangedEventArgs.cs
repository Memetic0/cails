namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Event payload raised when a window's bounds change due to movement or resizing.
/// </summary>
public sealed class WindowBoundsChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WindowBoundsChangedEventArgs"/> class.
    /// </summary>
    /// <param name="bounds">The updated window bounds.</param>
    public WindowBoundsChangedEventArgs(WindowBounds bounds)
    {
        Bounds = bounds;
    }

    /// <summary>
    /// Gets the updated window bounds.
    /// </summary>
    public WindowBounds Bounds { get; }
}
