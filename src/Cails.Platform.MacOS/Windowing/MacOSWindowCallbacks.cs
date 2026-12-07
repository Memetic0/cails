using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Cails.Platform.MacOS.Windowing;

internal static unsafe class MacOSWindowCallbacks
{
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnSchemeRequest(nint taskPtr, byte* methodPtr, byte* uriPtr, nint userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is MacOSWindowHandle win)
        {
            var method = Marshal.PtrToStringUTF8((nint)methodPtr) ?? "GET";
            var uriStr = Marshal.PtrToStringUTF8((nint)uriPtr) ?? "cails://app/";
            if (Uri.TryCreate(uriStr, UriKind.Absolute, out var uri))
            {
                win.MacWebView.DispatchSchemeTask(taskPtr, method, uri);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnJsMessage(nint userData, byte* originPtr, byte* jsonPtr)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is MacOSWindowHandle win)
            {
                var originStr = Marshal.PtrToStringUTF8((nint)originPtr);
                var json = Marshal.PtrToStringUTF8((nint)jsonPtr) ?? string.Empty;
                var origin = Uri.TryCreate(originStr, UriKind.Absolute, out var parsed)
                    ? parsed
                    : new Uri("about:blank");
                win.MacWebView.RaiseMessageReceived(origin, json);
            }
        }
        catch
        {
            // Never let managed exceptions unwind across Objective-C frames.
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int OnNavigate(nint userData, byte* uriPtr, int isMainFrame)
    {
        if (GCHandle.FromIntPtr(userData).Target is MacOSWindowHandle win)
        {
            var uriStr = Marshal.PtrToStringUTF8((nint)uriPtr);
            if (Uri.TryCreate(uriStr, UriKind.Absolute, out var target))
            {
                return win.MacWebView.RaiseNavigationStarting(target, isMainFrame != 0) ? 1 : 0;
            }
        }

        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int OnClosing(nint userData)
        => GCHandle.FromIntPtr(userData).Target is MacOSWindowHandle win && win.RaiseClosing() ? 1 : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnClosed(nint userData)
    {
        var handle = GCHandle.FromIntPtr(userData);
        if (handle.Target is MacOSWindowHandle win) { win.CompleteClosed(); }
        handle.Free();
    }
}
