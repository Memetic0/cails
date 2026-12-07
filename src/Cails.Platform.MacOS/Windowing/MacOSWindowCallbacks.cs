using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.Windowing;

internal static unsafe class MacOSWindowCallbacks
{
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnSchemeRequest(nint taskId, byte* methodPtr, byte* uriPtr, nint userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is MacOSWindowHandle win)
            {
                var method = Marshal.PtrToStringUTF8((nint)methodPtr) ?? "GET";
                var uriStr = Marshal.PtrToStringUTF8((nint)uriPtr) ?? "cails://app/";
                if (Uri.TryCreate(uriStr, UriKind.Absolute, out var uri))
                {
                    win.MacWebView.DispatchSchemeTask(taskId, method, uri);
                    return;
                }
            }

            TryFinishSchemeFault(taskId);
        }
        catch
        {
            TryFinishSchemeFault(taskId);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void OnSchemeStop(nint taskId, nint userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is MacOSWindowHandle win)
            {
                win.MacWebView.CancelSchemeTask(taskId);
            }
        }
        catch { /* Never unwind across Objective-C frames. */ }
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
        catch { /* Never unwind across Objective-C frames. */ }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static int OnNavigate(nint userData, byte* uriPtr, int isMainFrame)
    {
        try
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
            return GCHandle.FromIntPtr(userData).Target is MacOSWindowHandle win && win.RaiseClosing() ? 1 : 0;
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
            try { if (handle.Target is MacOSWindowHandle win) { win.CompleteClosed(); } }
            finally { if (handle.IsAllocated) { handle.Free(); } }
        }
        catch { /* Never unwind across Objective-C frames. */ }
    }

    private static void TryFinishSchemeFault(nint taskId)
    {
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                var body = "Scheme callback fault"u8;
                fixed (byte* ptr = body)
                {
                    MacOSWebViewInterop.FinishSchemeTask(taskId, 500, "text/plain; charset=utf-8", ptr, body.Length, null, null);
                }
            }
        }
        catch { /* Best-effort native fault completion. */ }
    }
}
