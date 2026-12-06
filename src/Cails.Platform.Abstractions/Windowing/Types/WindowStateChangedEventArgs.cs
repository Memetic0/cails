namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Event payload raised when a window transitions between <see cref="WindowState"/> values.
/// </summary>
public sealed class WindowStateChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WindowStateChangedEventArgs"/> class.
    /// </summary>
    /// <param name="state">The newly active window state.</param>
    public WindowStateChangedEventArgs(WindowState state)
    {
        State = state;
    }

    /// <summary>
    /// Gets the newly active window state.
    /// </summary>
    public WindowState State { get; }
}
