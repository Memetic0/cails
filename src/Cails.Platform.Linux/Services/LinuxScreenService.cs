using System.Globalization;
using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;
using Cails.Platform.Linux.Interop.Types;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux GDK 3 multi-monitor display geometry and DPI service.
/// </summary>
public sealed class LinuxScreenService : IScreenService
{
    private const int MaxMonitors = 16;
    private readonly LinuxUiDispatcher? _dispatcher;

    /// <summary>Initializes a new standalone <see cref="LinuxScreenService"/>.</summary>
    public LinuxScreenService() { }

    internal LinuxScreenService(LinuxUiDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public IReadOnlyList<ScreenInfo> GetAll()
    {
        if (_dispatcher is not null && _dispatcher.IsRunning)
        {
            var monitors = _dispatcher.CheckAccess()
                ? ReadMonitorsCore()
                : _dispatcher.InvokeAsync(ReadMonitorsCore).AsTask().GetAwaiter().GetResult();
            if (monitors.Count > 0)
            {
                return monitors;
            }
        }

        return [GetFallbackPrimary()];
    }

    /// <inheritdoc />
    public ScreenInfo GetPrimary()
    {
        var all = GetAll();
        return all.FirstOrDefault(static s => s.IsPrimary) ?? all[0];
    }

    private static unsafe IReadOnlyList<ScreenInfo> ReadMonitorsCore()
    {
        var buffer = stackalloc LinuxMonitorRect[MaxMonitors];
        var count = LinuxDesktopInterop.GetMonitors(buffer, MaxMonitors);
        if (count <= 0)
        {
            return [];
        }

        var result = new List<ScreenInfo>(count);
        for (var i = 0; i < count; i++)
        {
            var m = buffer[i];
            var scale = m.Scale <= 0 ? 1.0 : m.Scale;
            result.Add(new ScreenInfo(
                string.Create(CultureInfo.InvariantCulture, $"linux-monitor-{i}"),
                new WindowBounds(m.X, m.Y, Math.Max(1, m.W), Math.Max(1, m.H)),
                new WindowBounds(m.WorkX, m.WorkY, Math.Max(1, m.WorkW), Math.Max(1, m.WorkH)),
                scale,
                m.IsPrimary != 0 || i == 0));
        }

        return result;
    }

    private static ScreenInfo GetFallbackPrimary()
    {
        if (LinuxGtkInterop.GetPrimaryScreen(out var x, out var y, out var w, out var h, out var scale) != 0 && w > 0 && h > 0)
        {
            var bounds = new WindowBounds(x, y, w, h);
            return new ScreenInfo("linux-primary", bounds, bounds, scale <= 0 ? 1.0 : scale, true);
        }

        var fallback = new WindowBounds(0, 0, 1920, 1080);
        return new ScreenInfo("linux-primary", fallback, fallback, 1.0, true);
    }
}
