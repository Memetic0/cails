using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Platform.Linux.Windowing;

internal static unsafe class LinuxWindowCallbacks
{
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnJsMessage(nint userData, byte* originPtr, byte* jsonPtr)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win)
            {
                var originStr = Marshal.PtrToStringUTF8((nint)originPtr);
                var json = Marshal.PtrToStringUTF8((nint)jsonPtr) ?? string.Empty;
                var origin = Uri.TryCreate(originStr, UriKind.Absolute, out var parsed)
                    ? parsed
                    : new Uri("about:blank");
                win.LinuxWebView.RaiseMessageReceived(origin, json);
            }
        }
        catch
        {
            // Never let managed exceptions unwind across C/GLib frames.
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int OnNavigate(nint userData, byte* uriPtr, int isMainFrame)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win)
            {
                var uriStr = Marshal.PtrToStringUTF8((nint)uriPtr);
                if (Uri.TryCreate(uriStr, UriKind.Absolute, out var target))
                {
                    return win.LinuxWebView.RaiseNavigationStarting(target, isMainFrame != 0) ? 1 : 0;
                }
            }

            return 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int OnClosing(nint userData)
    {
        try
        {
            return GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win && win.RaiseClosing() ? 1 : 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnClosed(nint userData)
    {
        try
        {
            var handle = GCHandle.FromIntPtr(userData);
            try
            {
                if (handle.Target is LinuxWindowHandle win) { win.CompleteClosed(); }
            }
            finally
            {
                if (handle.IsAllocated) { handle.Free(); }
            }
        }
        catch { /* Never unwind across native GTK frames. */ }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnFileDrop(byte* uriListPtr, double x, double y, nint userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win)
            {
                var raw = Marshal.PtrToStringUTF8((nint)uriListPtr) ?? string.Empty;
                var paths = FileDropUriParser.ParseUriList(raw);
                if (paths.Count > 0) { win.RaiseFilesDropped(paths, x, y); }
            }
        }
        catch { /* Never unwind across native GTK frames. */ }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnWindowEvent(nint userData, int kind, int a, int b, int c, int d)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win)
            {
                win.HandleNativeWindowEvent(kind, a, b, c, d);
            }
        }
        catch { /* Never unwind across native GTK frames. */ }
    }
}
