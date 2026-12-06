using Cails.Platform.Abstractions.Screens.Types;

namespace Cails.Platform.Abstractions.Screens;

/// <summary>
/// Native monitor and display geometry enumeration contract.
/// </summary>
public interface IScreenService
{
    /// <summary>
    /// Returns metadata for all currently attached displays.
    /// </summary>
    IReadOnlyList<ScreenInfo> GetAll();

    /// <summary>
    /// Returns metadata for the primary display monitor.
    /// </summary>
    ScreenInfo GetPrimary();
}
