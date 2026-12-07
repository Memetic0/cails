using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Interop.Types;

namespace Cails.Platform.Windows.Windowing;

internal static class WindowsWindowNativeOps
{
    internal static Win32Rect ConfigureInitial(nint hwnd, WindowOptions options)
    {
        DwmInterop.SetImmersiveDarkMode(hwnd, options.Theme == WindowTheme.Dark);
        if (options.EnableFileDrop) { ShellDropInterop.DragAcceptFiles(hwnd, true); }
        if (options.AlwaysOnTop) { ApplyAlwaysOnTop(hwnd, true); }
        var client = User32Interop.GetClientRect(hwnd, out var cr)
            ? cr
            : new Win32Rect { Right = options.Width, Bottom = options.Height };
        if (options.Visible) { User32Interop.ShowWindow(hwnd, 5); }
        return client;
    }

    internal static void Focus(nint hwnd)
    {
        if (hwnd == 0 || !OperatingSystem.IsWindows()) { return; }
        _ = User32Interop.SetForegroundWindow(hwnd);
        _ = User32Interop.SetFocus(hwnd);
    }

    internal static unsafe WindowBounds? ComputeCenteredBounds(nint hwnd, WindowBounds current)
    {
        if (hwnd == 0 || !OperatingSystem.IsWindows()) { return null; }
        var hMon = Win32MonitorInterop.MonitorFromWindow(hwnd, Win32MonitorInterop.MonitorDefaultToPrimary);
        var info = new Win32MonitorInfo { CbSize = (uint)Marshal.SizeOf<Win32MonitorInfo>() };
        if (!Win32MonitorInterop.GetMonitorInfoW(hMon, &info)) { return null; }
        var x = info.RcWork.Left + Math.Max(0, (info.RcWork.Right - info.RcWork.Left - current.Width) / 2);
        var y = info.RcWork.Top + Math.Max(0, (info.RcWork.Bottom - info.RcWork.Top - current.Height) / 2);
        return current with { X = x, Y = y };
    }

    internal static void ApplyState(nint hwnd, WindowState state)
    {
        if (hwnd == 0 || !OperatingSystem.IsWindows()) { return; }
        var cmd = state switch { WindowState.Minimized => 6, WindowState.Maximized => 3, _ => 9 };
        _ = User32Interop.ShowWindow(hwnd, cmd);
    }

    internal static void ApplyAlwaysOnTop(nint hwnd, bool alwaysOnTop)
    {
        if (hwnd == 0 || !OperatingSystem.IsWindows()) { return; }
        var insertAfter = alwaysOnTop ? User32Interop.HwndTopMost : User32Interop.HwndNoTopMost;
        _ = User32Interop.SetWindowPos(hwnd, insertAfter, 0, 0, 0, 0, User32Interop.SwpNoMove | User32Interop.SwpNoSize);
    }

    internal static void ApplyBounds(nint hwnd, WindowBounds bounds)
    {
        if (hwnd != 0 && OperatingSystem.IsWindows())
        {
            _ = User32Interop.SetWindowPos(hwnd, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height, User32Interop.SwpNoZOrder | User32Interop.SwpNoActivate);
        }
    }

    internal static void SetVisible(nint hwnd, bool visible)
    {
        if (hwnd != 0 && OperatingSystem.IsWindows()) { _ = User32Interop.ShowWindow(hwnd, visible ? 5 : 0); }
    }

    internal static void SetTitle(nint hwnd, string title)
    {
        if (hwnd != 0 && OperatingSystem.IsWindows()) { _ = User32Interop.SetWindowTextW(hwnd, title); }
    }

    internal static void Destroy(nint hwnd)
    {
        if (hwnd != 0 && OperatingSystem.IsWindows()) { WindowsWndProcRouter.UnregisterWindow(hwnd); _ = User32Interop.DestroyWindow(hwnd); }
    }

    internal static void StartDragMove(nint hwnd)
    {
        if (hwnd == 0 || !OperatingSystem.IsWindows()) { return; }
        _ = User32Interop.ReleaseCapture();
        _ = User32Interop.SendMessageW(hwnd, User32Interop.WmNcLButtonDown, (nuint)User32Interop.HtCaption, 0);
    }

    internal static bool TryReadBounds(nint hwnd, out WindowBounds bounds)
    {
        bounds = default;
        if (hwnd == 0 || !OperatingSystem.IsWindows() || !User32Interop.GetWindowRect(hwnd, out var wr)) { return false; }
        if (wr.Right <= wr.Left || wr.Bottom <= wr.Top) { return false; }
        bounds = new WindowBounds(wr.Left, wr.Top, wr.Right - wr.Left, wr.Bottom - wr.Top);
        return true;
    }
}
