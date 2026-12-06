namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Represents the presentation state of a desktop window.
/// </summary>
public enum WindowState
{
    /// <summary>
    /// Normal restored window state.
    /// </summary>
    Normal = 0,

    /// <summary>
    /// Minimized to the taskbar or dock.
    /// </summary>
    Minimized = 1,

    /// <summary>
    /// Maximized to fill the active monitor work area.
    /// </summary>
    Maximized = 2,

    /// <summary>
    /// Exclusive or borderless fullscreen state.
    /// </summary>
    Fullscreen = 3,
}
