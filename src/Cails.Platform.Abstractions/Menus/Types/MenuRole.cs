namespace Cails.Platform.Abstractions.Menus.Types;

/// <summary>
/// Identifies a standard operating-system menu role mapped to native platform actions and shortcuts.
/// </summary>
public enum MenuRole
{
    /// <summary>No predefined OS role.</summary>
    None = 0,
    /// <summary>Undo last edit.</summary>
    Undo = 1,
    /// <summary>Redo last edit.</summary>
    Redo = 2,
    /// <summary>Cut selection to clipboard.</summary>
    Cut = 3,
    /// <summary>Copy selection to clipboard.</summary>
    Copy = 4,
    /// <summary>Paste from clipboard.</summary>
    Paste = 5,
    /// <summary>Select all content.</summary>
    SelectAll = 6,
    /// <summary>Minimize active window.</summary>
    Minimize = 7,
    /// <summary>Zoom / maximize active window.</summary>
    Zoom = 8,
    /// <summary>Close active window.</summary>
    CloseWindow = 9,
    /// <summary>Toggle fullscreen mode.</summary>
    FullScreen = 10,
    /// <summary>Show application about dialog.</summary>
    About = 11,
    /// <summary>Hide application (macOS).</summary>
    Hide = 12,
    /// <summary>Hide other applications (macOS).</summary>
    HideOthers = 13,
    /// <summary>Show all hidden applications (macOS).</summary>
    Unhide = 14,
    /// <summary>Quit the application.</summary>
    Quit = 15,
}
