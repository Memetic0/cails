using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Interop.Types;
using Cails.Platform.Windows.Windowing;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows Win32 multi-monitor <c>EnumDisplayMonitors</c> and per-monitor DPI service.
/// </summary>
public sealed class WindowsScreenService : IScreenService
{
    private static readonly ScreenInfo FallbackPrimary = new(
        "windows-primary",
        new WindowBounds(0, 0, 1920, 1080),
        new WindowBounds(0, 0, 1920, 1040),
        1.0,
        true);

    /// <inheritdoc />
    public IReadOnlyList<ScreenInfo> GetAll()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("WindowsScreenService requires Windows.");
        }

        var screens = EnumerateNativeScreens();
        return screens.Count > 0 ? screens : [FallbackPrimary];
    }

    /// <inheritdoc />
    public ScreenInfo GetPrimary()
    {
        var all = GetAll();
        return all.FirstOrDefault(static s => s.IsPrimary) ?? all[0];
    }

    private static unsafe List<ScreenInfo> EnumerateNativeScreens()
    {
        var list = new List<ScreenInfo>();
        var gc = GCHandle.Alloc(list);
        try
        {
            Win32MonitorInterop.EnumDisplayMonitors(0, 0, &OnMonitorEnum, GCHandle.ToIntPtr(gc));
        }
        finally
        {
            gc.Free();
        }

        return list;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe int OnMonitorEnum(nint hMonitor, nint hdc, Win32Rect* rect, nint data)
    {
        try
        {
            if (GCHandle.FromIntPtr(data).Target is not List<ScreenInfo> list) { return 0; }

            var info = new Win32MonitorInfo { CbSize = (uint)Marshal.SizeOf<Win32MonitorInfo>() };
            if (!Win32MonitorInterop.GetMonitorInfoW(hMonitor, &info)) { return 1; }

            var scale = Win32MonitorInterop.GetDpiForMonitor(hMonitor, 0, out var dpiX, out _) == 0
                ? DpiScaleCalculator.ToScaleFactor(dpiX)
                : 1.0;

            var bounds = ToBounds(info.RcMonitor);
            var work = ToBounds(info.RcWork);
            list.Add(new ScreenInfo(
                string.Create(CultureInfo.InvariantCulture, $"windows-monitor-{list.Count}"),
                bounds,
                work,
                scale,
                (info.DwFlags & Win32MonitorInterop.MonitorInfoPrimary) != 0));
            return 1;
        }
        catch
        {
            return 0;
        }
    }

    private static WindowBounds ToBounds(Win32Rect r)
        => new(r.Left, r.Top, Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
}
