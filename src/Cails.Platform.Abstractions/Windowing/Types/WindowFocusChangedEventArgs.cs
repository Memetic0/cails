namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Event payload raised when a window gains or loses OS input focus.
/// </summary>
public sealed class WindowFocusChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WindowFocusChangedEventArgs"/> class.
    /// </summary>
    /// <param name="isFocused">Whether the window is now focused.</param>
    public WindowFocusChangedEventArgs(bool isFocused)
    {
        IsFocused = isFocused;
    }

    /// <summary>
    /// Gets a value indicating whether the window currently has OS input focus.
    /// </summary>
    public bool IsFocused { get; }
}
