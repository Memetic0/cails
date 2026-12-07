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
        if (GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win)
        {
            var uriStr = Marshal.PtrToStringUTF8((nint)uriPtr);
            if (Uri.TryCreate(uriStr, UriKind.Absolute, out var target))
            {
                return win.LinuxWebView.RaiseNavigationStarting(target, isMainFrame != 0) ? 1 : 0;
            }
        }

        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int OnClosing(nint userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win)
        {
            return win.RaiseClosing() ? 1 : 0;
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnClosed(nint userData)
    {
        var handle = GCHandle.FromIntPtr(userData);
        if (handle.Target is LinuxWindowHandle win)
        {
            win.CompleteClosed();
        }

        handle.Free();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnFileDrop(byte* uriListPtr, double x, double y, nint userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is LinuxWindowHandle win)
        {
            var raw = Marshal.PtrToStringUTF8((nint)uriListPtr) ?? string.Empty;
            var paths = FileDropUriParser.ParseUriList(raw);
            if (paths.Count > 0)
            {
                win.RaiseFilesDropped(paths, x, y);
            }
        }
    }
}
