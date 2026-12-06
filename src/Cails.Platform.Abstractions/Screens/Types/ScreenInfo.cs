using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Platform.Abstractions.Screens.Types;

/// <summary>
/// Describes an attached display monitor's geometry and DPI scaling factor.
/// </summary>
/// <param name="Id">Platform display identifier.</param>
/// <param name="Bounds">Full logical monitor bounds.</param>
/// <param name="WorkArea">Usable monitor area excluding taskbars and docks.</param>
/// <param name="ScaleFactor">DPI scale factor (e.g., 1.0, 1.5, 2.0).</param>
/// <param name="IsPrimary">Whether this display is the OS primary monitor.</param>
public sealed record ScreenInfo(
    string Id,
    WindowBounds Bounds,
    WindowBounds WorkArea,
    double ScaleFactor,
    bool IsPrimary);
