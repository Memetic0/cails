using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows monitor enumeration service.
/// </summary>
public sealed class WindowsScreenService : IScreenService
{
    /// <inheritdoc />
    public IReadOnlyList<ScreenInfo> GetAll() => [GetPrimary()];

    /// <inheritdoc />
    public ScreenInfo GetPrimary()
    {
        var bounds = new WindowBounds(0, 0, 1920, 1080);
        return new ScreenInfo("win32-display-0", bounds, bounds, 1.0, IsPrimary: true);
    }
}
