namespace Cails.Platform.Windows.WebView;

internal static class WebView2NavigationHandlers
{
    internal static unsafe void HandleNavigationStarting(
        WindowsWebViewHandle owner, nint argsPtr, bool freeStrings, bool isMainFrame)
    {
        if (argsPtr == 0) { return; }
        var vtbl = *(nint**)argsPtr;
        var getUri = (delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[3];
        var putCancel = (delegate* unmanaged[Stdcall]<nint, int, int>)vtbl[8];

        nint uriPtr = 0;
        if (getUri(argsPtr, &uriPtr) != 0)
        {
            _ = putCancel(argsPtr, 1);
            return;
        }

        var uriRaw = WebView2EventAdapter.ConsumeComString(uriPtr, freeStrings);
        if (string.IsNullOrWhiteSpace(uriRaw) || !Uri.TryCreate(uriRaw, UriKind.Absolute, out var target))
        {
            _ = putCancel(argsPtr, 1);
            return;
        }

        if (owner.RaiseNavigationStartingFromNative(target, isMainFrame))
        {
            _ = putCancel(argsPtr, 1);
        }
    }

    internal static unsafe void HandleNewWindowRequested(
        WindowsWebViewHandle owner, nint argsPtr, bool freeStrings)
    {
        if (argsPtr == 0) { return; }
        var vtbl = *(nint**)argsPtr;
        var getUri = (delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[3];
        var putHandled = (delegate* unmanaged[Stdcall]<nint, int, int>)vtbl[6];
        var getIsUserInitiated = (delegate* unmanaged[Stdcall]<nint, int*, int>)vtbl[8];

        // Always mark handled so unmanaged popup browser windows never spawn.
        _ = putHandled(argsPtr, 1);

        nint uriPtr = 0;
        if (getUri(argsPtr, &uriPtr) != 0) { return; }
        var uriRaw = WebView2EventAdapter.ConsumeComString(uriPtr, freeStrings);
        if (string.IsNullOrWhiteSpace(uriRaw) || !Uri.TryCreate(uriRaw, UriKind.Absolute, out var target)) { return; }

        var isUserInitiated = 0;
        _ = getIsUserInitiated(argsPtr, &isUserInitiated);
        if (!owner.RaiseNavigationStartingFromNative(target, isMainFrame: isUserInitiated != 0))
        {
            owner.NavigateFromNative(target);
        }
    }

    internal static unsafe void AttachAuxiliary(
        nint wvPtr, nint* wvVtbl, WindowsWebViewHandle owner, bool freeComStrings, List<WebView2CallbackHandler> handlers)
    {
        long token = 0;
        if (wvVtbl[17] != 0)
        {
            var frameNav = WebView2CallbackHandler.CreateEvent((_, args) => HandleNavigationStarting(owner, args, freeComStrings, isMainFrame: false));
            handlers.Add(frameNav);
            _ = ((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)wvVtbl[17])(wvPtr, frameNav.ComPointer, &token);
        }

        if (wvVtbl[44] != 0)
        {
            var newWin = WebView2CallbackHandler.CreateEvent((_, args) => HandleNewWindowRequested(owner, args, freeComStrings));
            handlers.Add(newWin);
            _ = ((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)wvVtbl[44])(wvPtr, newWin.ComPointer, &token);
        }
    }
}
