using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS <c>NSScreen</c> monitor enumeration service.
/// </summary>
public sealed class MacOSScreenService : IScreenService
{
    /// <inheritdoc />
    public IReadOnlyList<ScreenInfo> GetAll() => [GetPrimary()];

    /// <inheritdoc />
    public ScreenInfo GetPrimary()
    {
        if (OperatingSystem.IsMacOS() && MacOSAppInterop.GetPrimaryScreen(out var x, out var y, out var w, out var h, out var scale) != 0 && w > 0 && h > 0)
        {
            var bounds = new WindowBounds(x, y, w, h);
            return new ScreenInfo("macos-display-0", bounds, bounds, scale > 0 ? scale : 2.0, IsPrimary: true);
        }

        var fallback = new WindowBounds(0, 0, 1920, 1080);
        return new ScreenInfo("macos-display-fallback", fallback, fallback, 2.0, IsPrimary: true);
    }
}
