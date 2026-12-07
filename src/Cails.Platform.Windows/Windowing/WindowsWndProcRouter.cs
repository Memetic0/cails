using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Interop.Types;
using Cails.Platform.Windows.Services;

namespace Cails.Platform.Windows.Windowing;

internal static unsafe class WindowsWndProcRouter
{
    internal const string WindowClassName = "CailsWindowClass";

    private static readonly ConcurrentDictionary<nint, WindowsWindowHandle> Windows = new();
    private static readonly ConcurrentDictionary<nint, WindowsMenuService> WindowMenus = new();
    private static readonly ConcurrentDictionary<nint, WindowsTrayService> TraySinks = new();
    private static int _classRegistered;
    private static Action<WindowTheme>? _onThemeChanged;

    internal static void EnsureClassRegistered()
    {
        if (!OperatingSystem.IsWindows() || Interlocked.CompareExchange(ref _classRegistered, 1, 0) != 0)
        {
            return;
        }

        fixed (char* classNamePtr = WindowClassName)
        {
            var wc = new Win32WndClassExW
            {
                CbSize = (uint)Marshal.SizeOf<Win32WndClassExW>(),
                Style = 0x0003, // CS_HREDRAW | CS_VREDRAW
                LpfnWndProc = (nint)(delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint>)&WndProc,
                HInstance = Ole32Interop.GetModuleHandleW(null),
                LpszClassName = (nint)classNamePtr,
            };
            _ = User32Interop.RegisterClassExW(in wc);
        }
    }

    internal static void RegisterWindow(nint hwnd, WindowsWindowHandle handle, WindowsMenuService menuService)
    {
        if (hwnd == 0) { return; }
        Windows[hwnd] = handle;
        WindowMenus[hwnd] = menuService;
    }

    internal static void UnregisterWindow(nint hwnd)
    {
        if (hwnd == 0) { return; }
        Windows.TryRemove(hwnd, out _);
        WindowMenus.TryRemove(hwnd, out _);
    }

    internal static void RegisterTraySink(nint hwnd, WindowsTrayService trayService)
    {
        if (hwnd != 0) { TraySinks[hwnd] = trayService; }
    }

    internal static void UnregisterTraySink(nint hwnd)
    {
        if (hwnd != 0) { TraySinks.TryRemove(hwnd, out _); }
    }

    internal static void SetThemeChangedHandler(Action<WindowTheme>? handler) => _onThemeChanged = handler;

    internal static WindowTheme ReadSystemTheme()
    {
        if (Advapi32Interop.TryReadDword(
            Advapi32Interop.HKeyCurrentUser,
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme",
            out var light))
        {
            return light == 0 ? WindowTheme.Dark : WindowTheme.Light;
        }

        return WindowTheme.Light;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        try
        {
            if (msg == User32Interop.WmCailsTray && TraySinks.TryGetValue(hwnd, out var tray))
            {
                tray.HandleTrayCallback((uint)wParam, (uint)lParam, hwnd);
                return 0;
            }

            if (msg == User32Interop.WmCommand && WindowMenus.TryGetValue(hwnd, out var menu))
            {
                var cmdId = (uint)(wParam & 0xFFFF);
                if (menu.TryDispatchCommandId(cmdId)) { return 0; }
            }

            if (msg == User32Interop.WmSettingChange)
            {
                _onThemeChanged?.Invoke(ReadSystemTheme());
            }

            if (Windows.TryGetValue(hwnd, out var win))
            {
                switch (msg)
                {
                    case User32Interop.WmSize:
                        win.OnNativeResized();
                        return 0;
                    case User32Interop.WmMove:
                        win.OnNativeMoved();
                        return 0;
                    case User32Interop.WmDpiChanged when lParam != 0:
                        var r = *(Win32Rect*)lParam;
                        User32Interop.SetWindowPos(hwnd, 0, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, User32Interop.SwpNoZOrder | User32Interop.SwpNoActivate);
                        win.OnNativeResized();
                        return 0;
                    case User32Interop.WmSetFocus:
                        win.OnNativeFocusChanged(true);
                        return 0;
                    case User32Interop.WmKillFocus:
                        win.OnNativeFocusChanged(false);
                        return 0;
                    case User32Interop.WmNcCalcSize when wParam != 0 && win.IsFrameless:
                        return 0;
                    case User32Interop.WmNcHitTest when win.IsFrameless:
                        if (User32Interop.GetWindowRect(hwnd, out var wr))
                        {
                            var pt = new Win32Point { X = (short)(lParam & 0xFFFF), Y = (short)((lParam >> 16) & 0xFFFF) };
                            var dpi = User32Interop.GetDpiForWindow(hwnd);
                            return win.HitTestFrameless(wr, pt, 8, dpi == 0 ? 96u : dpi);
                        }

                        break;
                    case User32Interop.WmDropFiles:
                        DispatchDroppedFiles(win, (nint)wParam);
                        return 0;
                    case User32Interop.WmClose:
                        if (win.HandleNativeCloseCancelled()) { return 0; }
                        break;
                    case User32Interop.WmDestroy:
                        UnregisterWindow(hwnd);
                        win.OnNativeDestroyed();
                        return 0;
                }
            }
        }
        catch { /* Never unwind managed exceptions across native Win32 WndProc boundaries. */ }

        try { return User32Interop.DefWindowProcW(hwnd, msg, wParam, lParam); }
        catch { return 0; }
    }

    private static void DispatchDroppedFiles(WindowsWindowHandle win, nint hDrop)
    {
        try
        {
            var count = ShellDropInterop.DragQueryFileW(hDrop, uint.MaxValue, null, 0);
            var paths = new List<string>((int)count);
            for (uint i = 0; i < count; i++)
            {
                var len = ShellDropInterop.DragQueryFileW(hDrop, i, null, 0);
                if (len == 0) { continue; }
                var buf = new char[len + 1];
                fixed (char* ptr = buf)
                {
                    _ = ShellDropInterop.DragQueryFileW(hDrop, i, ptr, len + 1);
                    paths.Add(new string(ptr, 0, (int)len));
                }
            }

            _ = ShellDropInterop.DragQueryPoint(hDrop, out var pt);
            win.RaiseFilesDropped(paths, pt.X, pt.Y);
        }
        finally { ShellDropInterop.DragFinish(hDrop); }
    }
}
