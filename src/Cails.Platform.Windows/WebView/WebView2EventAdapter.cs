using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.WebView;

internal static class WebView2EventAdapter
{
    private static readonly Uri FailClosedOrigin = new("about:blank");

    internal static unsafe void AddRefCom(nint ptr)
    {
        if (ptr == 0) { return; }
        var vtbl = *(nint**)ptr;
        var addRef = (delegate* unmanaged[Stdcall]<nint, uint>)vtbl[1];
        _ = addRef(ptr);
    }

    internal static unsafe void ReleaseCom(nint ptr)
    {
        if (ptr == 0) { return; }
        var vtbl = *(nint**)ptr;
        var release = (delegate* unmanaged[Stdcall]<nint, uint>)vtbl[2];
        _ = release(ptr);
    }

    internal static string? ConsumeComString(nint lpwstr, bool freeWithCoTaskMem)
    {
        if (lpwstr == 0) { return null; }
        try
        {
            return Marshal.PtrToStringUni(lpwstr);
        }
        finally
        {
            if (freeWithCoTaskMem)
            {
                Marshal.FreeCoTaskMem(lpwstr);
            }
        }
    }

    internal static unsafe void HandleNavigationStarting(WindowsWebViewHandle owner, nint argsPtr, bool freeStrings)
    {
        if (argsPtr == 0) { return; }
        var vtbl = *(nint**)argsPtr;
        var getUri = (delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[3];
        var putCancel = (delegate* unmanaged[Stdcall]<nint, int, int>)vtbl[8];

        nint uriPtr = 0;
        if (getUri(argsPtr, &uriPtr) != 0) { return; }
        var uriRaw = ConsumeComString(uriPtr, freeStrings);
        var target = Uri.TryCreate(uriRaw, UriKind.Absolute, out var parsed) ? parsed : FailClosedOrigin;
        if (owner.RaiseNavigationStartingFromNative(target))
        {
            _ = putCancel(argsPtr, 1);
        }
    }

    internal static unsafe void HandleWebMessageReceived(WindowsWebViewHandle owner, nint argsPtr, bool freeStrings)
    {
        if (argsPtr == 0) { return; }
        var vtbl = *(nint**)argsPtr;
        var getSource = (delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[3];
        var tryGetString = (delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[5];

        nint sourcePtr = 0;
        var origin = FailClosedOrigin;
        if (getSource(argsPtr, &sourcePtr) == 0)
        {
            var sourceRaw = ConsumeComString(sourcePtr, freeStrings);
            if (!string.IsNullOrWhiteSpace(sourceRaw) && Uri.TryCreate(sourceRaw, UriKind.Absolute, out var parsed))
            {
                origin = parsed;
            }
        }

        nint msgPtr = 0;
        if (tryGetString(argsPtr, &msgPtr) != 0) { return; }
        var message = ConsumeComString(msgPtr, freeStrings);
        if (message is not null)
        {
            owner.RaiseWebMessageReceived(origin, message);
        }
    }

    internal static unsafe void HandleWebResourceRequested(
        WindowsWebViewHandle owner, nint envPtr, nint argsPtr, bool freeStrings)
    {
        if (argsPtr == 0 || envPtr == 0) { return; }
        var argsVtbl = *(nint**)argsPtr;
        var getRequest = (delegate* unmanaged[Stdcall]<nint, nint*, int>)argsVtbl[3];
        var getDeferral = (delegate* unmanaged[Stdcall]<nint, nint*, int>)argsVtbl[6];

        nint reqPtr = 0;
        if (getRequest(argsPtr, &reqPtr) != 0 || reqPtr == 0) { return; }

        string method = "GET";
        Uri uri = new(WebView2StaticInterop.VirtualHostOrigin);
        try
        {
            var reqVtbl = *(nint**)reqPtr;
            var getUri = (delegate* unmanaged[Stdcall]<nint, nint*, int>)reqVtbl[3];
            var getMethod = (delegate* unmanaged[Stdcall]<nint, nint*, int>)reqVtbl[5];

            nint uriPtr = 0;
            if (getUri(reqPtr, &uriPtr) == 0 && ConsumeComString(uriPtr, freeStrings) is { } u && Uri.TryCreate(u, UriKind.Absolute, out var p))
            {
                uri = p;
            }

            nint methodPtr = 0;
            if (getMethod(reqPtr, &methodPtr) == 0 && ConsumeComString(methodPtr, freeStrings) is { Length: > 0 } m)
            {
                method = m;
            }
        }
        finally { ReleaseCom(reqPtr); }

        nint deferralPtr = 0;
        _ = getDeferral(argsPtr, &deferralPtr);
        AddRefCom(argsPtr);
        _ = CompleteResourceAsync(owner, envPtr, argsPtr, deferralPtr, method, uri);
    }

    private static async Task CompleteResourceAsync(
        WindowsWebViewHandle owner, nint envPtr, nint argsPtr, nint deferralPtr, string method, Uri uri)
    {
        try
        {
            var (statusCode, contentType, headersText, stream) =
                await owner.HandleWebResourceRequestedWithHeadersAsync(method, uri, new Dictionary<string, string>()).ConfigureAwait(false);
            try
            {
                AttachWebResourceResponse(envPtr, argsPtr, stream.ComPointer, statusCode, contentType, headersText);
            }
            finally { stream.Dispose(); }
        }
        finally
        {
            ReleaseCom(argsPtr);
            CompleteAndReleaseDeferral(deferralPtr);
        }
    }

    private static unsafe void AttachWebResourceResponse(
        nint envPtr, nint argsPtr, nint streamPtr, int statusCode, string contentType, string headersText)
    {
        var envVtbl = *(nint**)envPtr;
        var argsVtbl = *(nint**)argsPtr;
        var createResp = (delegate* unmanaged[Stdcall]<nint, nint, int, char*, char*, nint*, int>)envVtbl[4];
        var putResponse = (delegate* unmanaged[Stdcall]<nint, nint, int>)argsVtbl[5];
        var reason = statusCode == 200 ? "OK" : statusCode == 404 ? "Not Found" : "Response";
        var fullHeaders = $"Content-Type: {contentType}{headersText}";

        nint respPtr = 0;
        fixed (char* reasonPtr = reason)
        fixed (char* headersPtr = fullHeaders)
        {
            if (createResp(envPtr, streamPtr, statusCode, reasonPtr, headersPtr, &respPtr) == 0 && respPtr != 0)
            {
                _ = putResponse(argsPtr, respPtr);
                ReleaseCom(respPtr);
            }
        }
    }

    private static unsafe void CompleteAndReleaseDeferral(nint deferralPtr)
    {
        if (deferralPtr == 0) { return; }
        var defVtbl = *(nint**)deferralPtr;
        _ = ((delegate* unmanaged[Stdcall]<nint, int>)defVtbl[3])(deferralPtr);
        ReleaseCom(deferralPtr);
    }
}
