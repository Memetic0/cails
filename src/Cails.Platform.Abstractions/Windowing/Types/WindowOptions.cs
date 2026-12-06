using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Validation;

namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Immutable configuration options for creating a native Cails desktop window.
/// </summary>
/// <param name="Title">Window title bar text.</param>
/// <param name="Width">Initial window width in logical pixels.</param>
/// <param name="Height">Initial window height in logical pixels.</param>
/// <param name="X">Optional initial horizontal position.</param>
/// <param name="Y">Optional initial vertical position.</param>
/// <param name="MinWidth">Optional minimum resizable width.</param>
/// <param name="MinHeight">Optional minimum resizable height.</param>
/// <param name="MaxWidth">Optional maximum resizable width.</param>
/// <param name="MaxHeight">Optional maximum resizable height.</param>
/// <param name="Resizable">Whether the user can resize the window.</param>
/// <param name="Frameless">Whether native window chrome is hidden for custom titlebars.</param>
/// <param name="Transparent">Whether the window background supports alpha transparency.</param>
/// <param name="AlwaysOnTop">Whether the window floats above regular windows.</param>
/// <param name="Visible">Whether the window is initially shown upon creation.</param>
/// <param name="EnableDevTools">Whether WebView developer tools are enabled for this window.</param>
/// <param name="EnableFileDrop">Whether native OS file drag-and-drop events are enabled.</param>
/// <param name="InitialState">Initial window state.</param>
/// <param name="Theme">Preferred window theme.</param>
/// <param name="InitialUri">Optional initial URI navigated upon creation.</param>
public sealed record WindowOptions(
    string Title = "Cails",
    int Width = 1024,
    int Height = 768,
    int? X = null,
    int? Y = null,
    int? MinWidth = null,
    int? MinHeight = null,
    int? MaxWidth = null,
    int? MaxHeight = null,
    bool Resizable = true,
    bool Frameless = false,
    bool Transparent = false,
    bool AlwaysOnTop = false,
    bool Visible = true,
    bool EnableDevTools = false,
    bool EnableFileDrop = false,
    WindowState InitialState = WindowState.Normal,
    WindowTheme Theme = WindowTheme.System,
    Uri? InitialUri = null)
{
    /// <summary>
    /// Validates all dimension and constraint invariants on this option instance.
    /// </summary>
    /// <returns>This validated <see cref="WindowOptions"/> instance.</returns>
    public WindowOptions Validate()
    {
        Guard.ThrowIfNonPositive(Width, "Window width must be greater than zero.");
        Guard.ThrowIfNonPositive(Height, "Window height must be greater than zero.");
        Guard.ThrowIfNonPositive(MinWidth, "Minimum width must be greater than zero.");
        Guard.ThrowIfNonPositive(MinHeight, "Minimum height must be greater than zero.");
        Guard.ThrowIfNonPositive(MaxWidth, "Maximum width must be greater than zero.");
        Guard.ThrowIfNonPositive(MaxHeight, "Maximum height must be greater than zero.");
        Guard.ThrowIfMaxLessThanMin(MinWidth, MaxWidth, "Maximum width cannot be less than minimum width.");
        Guard.ThrowIfMaxLessThanMin(MinHeight, MaxHeight, "Maximum height cannot be less than minimum height.");
        return this;
    }
}
