using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Linux.Interop;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// GTK/GDK display monitor enumeration service for Linux.
/// </summary>
public sealed class LinuxScreenService : IScreenService
{
    /// <inheritdoc />
    public IReadOnlyList<ScreenInfo> GetAll() => [GetPrimary()];

    /// <inheritdoc />
    public ScreenInfo GetPrimary()
    {
        if (LinuxGtkInterop.GetPrimaryScreen(out var x, out var y, out var w, out var h, out var scale) != 0 && w > 0 && h > 0)
        {
            var bounds = new WindowBounds(x, y, w, h);
            return new ScreenInfo("linux-display-0", bounds, bounds, scale > 0 ? scale : 1.0, IsPrimary: true);
        }

        var fallback = new WindowBounds(0, 0, 1920, 1080);
        return new ScreenInfo("linux-display-fallback", fallback, fallback, 1.0, IsPrimary: true);
    }
}
