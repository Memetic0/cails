using System.Globalization;
using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;
using Cails.Platform.MacOS.Interop.Types;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS AppKit <c>[NSScreen screens]</c> multi-monitor geometry and backing-scale service.
/// </summary>
public sealed class MacOSScreenService : IScreenService
{
    private const int MaxScreens = 16;
    private static readonly ScreenInfo FallbackPrimary = new(
        "macos-primary",
        new WindowBounds(0, 0, 1920, 1080),
        new WindowBounds(0, 25, 1920, 1055),
        2.0,
        true);

    private readonly MacOSUiDispatcher? _dispatcher;

    /// <summary>Initializes a new instance of the <see cref="MacOSScreenService"/> class.</summary>
    public MacOSScreenService()
    {
        MacOSLibraryResolver.EnsureRegistered();
    }

    internal MacOSScreenService(MacOSUiDispatcher dispatcher)
        : this()
    {
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public IReadOnlyList<ScreenInfo> GetAll()
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new PlatformNotSupportedException("MacOSScreenService requires macOS.");
        }
        var screens = _dispatcher is { IsRunning: true } && !_dispatcher.CheckAccess()
            ? _dispatcher.InvokeAsync(ReadNativeScreens).AsTask().GetAwaiter().GetResult()
            : ReadNativeScreens();
        return screens.Count > 0 ? screens : [FallbackPrimary];
    }

    /// <inheritdoc />
    public ScreenInfo GetPrimary()
    {
        var all = GetAll();
        return all.FirstOrDefault(static s => s.IsPrimary) ?? all[0];
    }

    private static unsafe List<ScreenInfo> ReadNativeScreens()
    {
        var buf = stackalloc MacOSMonitorRect[MaxScreens];
        var count = MacOSDesktopInterop.GetScreens(buf, MaxScreens);
        if (count <= 0) { return []; }

        var result = new List<ScreenInfo>(count);
        for (var i = 0; i < count; i++)
        {
            var m = buf[i];
            result.Add(new ScreenInfo(
                string.Create(CultureInfo.InvariantCulture, $"macos-screen-{i}"),
                new WindowBounds(m.X, m.Y, Math.Max(1, m.W), Math.Max(1, m.H)),
                new WindowBounds(m.WorkX, m.WorkY, Math.Max(1, m.WorkW), Math.Max(1, m.WorkH)),
                m.Scale <= 0 ? 1.0 : m.Scale,
                m.IsPrimary != 0 || i == 0));
        }

        return result;
    }
}
