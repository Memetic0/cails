namespace Cails.Platform.Abstractions.Hosting.Types;

/// <summary>
/// Event payload raised when the operating system light/dark theme changes.
/// </summary>
public sealed class ThemeChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ThemeChangedEventArgs"/> class.
    /// </summary>
    /// <param name="theme">The newly active OS theme.</param>
    public ThemeChangedEventArgs(WindowTheme theme)
    {
        Theme = theme;
    }

    /// <summary>
    /// Gets the newly active OS theme.
    /// </summary>
    public WindowTheme Theme { get; }
}
