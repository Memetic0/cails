namespace Cails.Platform.Abstractions.Hosting.Types;

/// <summary>
/// Specifies the visual appearance theme preference for a window or operating system.
/// </summary>
public enum WindowTheme
{
    /// <summary>
    /// Follow the operating system appearance preference.
    /// </summary>
    System = 0,

    /// <summary>
    /// Use light appearance.
    /// </summary>
    Light = 1,

    /// <summary>
    /// Use dark appearance.
    /// </summary>
    Dark = 2,
}
