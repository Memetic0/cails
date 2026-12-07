using Cails.Platform.Windows.Interop.Types;

namespace Cails.Platform.Windows.WebView;

internal sealed unsafe class WebView2ComBridge : IDisposable
{
    private readonly WindowsWebViewHandle _owner;
    private readonly bool _freeComStrings;
    private readonly List<WebView2CallbackHandler> _handlers = [];
    private nint _environment;
    private nint _controller;
    private nint _webView;
    private int _disposed;

    internal WebView2ComBridge(WindowsWebViewHandle owner, bool freeComStrings = true)
    {
        _owner = owner;
        _freeComStrings = freeComStrings;
    }

    internal bool IsAttached => _webView != 0;

    internal Task AttachEnvironmentAsync(nint envPtr, nint hwnd, bool enableDevTools, Win32Rect initialBounds)
    {
        if (envPtr == 0) { return Task.CompletedTask; }
        _environment = envPtr;
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var ctrlHandler = WebView2CallbackHandler.CreateCompletion((hr, ctrlPtr) =>
        {
            if (hr != 0 || ctrlPtr == 0)
            {
                tcs.TrySetException(new InvalidOperationException($"CreateCoreWebView2Controller failed with HRESULT 0x{hr:X8}."));
                return;
            }

            try
            {
                AttachController(ctrlPtr, enableDevTools, initialBounds);
                tcs.TrySetResult();
            }
            catch (Exception ex) { tcs.TrySetException(ex); }
        });

        _handlers.Add(ctrlHandler);
        var envVtbl = *(nint**)envPtr;
        var createCtrl = (delegate* unmanaged[Stdcall]<nint, nint, nint, int>)envVtbl[3];
        var hr = createCtrl(envPtr, hwnd, ctrlHandler.ComPointer);
        if (hr != 0)
        {
            tcs.TrySetException(new InvalidOperationException($"CreateCoreWebView2Controller returned HRESULT 0x{hr:X8}."));
        }

        return tcs.Task;
    }

    internal void SetBounds(Win32Rect bounds)
    {
        if (_controller != 0) { _ = ((delegate* unmanaged[Stdcall]<nint, Win32Rect, int>)(*(nint**)_controller)[6])(_controller, bounds); }
    }

    internal void Navigate(Uri uri)
    {
        if (_webView == 0) { return; }
        var normalized = WebView2StaticInterop.NormalizeWebView2Uri(uri).ToString();
        fixed (char* ptr = normalized) { _ = ((delegate* unmanaged[Stdcall]<nint, char*, int>)(*(nint**)_webView)[5])(_webView, ptr); }
    }

    internal void Reload()
    {
        if (_webView != 0) { _ = ((delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)_webView)[31])(_webView); }
    }

    internal void AddDocumentStartScript(string script)
    {
        if (_webView == 0) { return; }
        fixed (char* ptr = script) { _ = ((delegate* unmanaged[Stdcall]<nint, char*, nint, int>)(*(nint**)_webView)[27])(_webView, ptr, 0); }
    }

    internal void PostWebMessageAsString(string payload)
    {
        if (_webView == 0) { return; }
        fixed (char* ptr = payload) { _ = ((delegate* unmanaged[Stdcall]<nint, char*, int>)(*(nint**)_webView)[33])(_webView, ptr); }
    }

    internal Task<string?> ExecuteScriptAsync(string script)
    {
        if (_webView == 0) { return Task.FromResult<string?>(null); }
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        WebView2CallbackHandler? handler = null;
        handler = WebView2CallbackHandler.CreateCompletion((hr, jsonPtr) =>
        {
            var result = hr == 0 ? WebView2EventAdapter.ConsumeComString(jsonPtr, _freeComStrings) : null;
            tcs.TrySetResult(result);
            handler?.Dispose();
        });

        var vtbl = *(nint**)_webView;
        var exec = (delegate* unmanaged[Stdcall]<nint, char*, nint, int>)vtbl[29];
        fixed (char* ptr = script)
        {
            if (exec(_webView, ptr, handler.ComPointer) != 0)
            {
                tcs.TrySetResult(null);
                handler.Dispose();
            }
        }

        return tcs.Task;
    }

    internal void OpenDevToolsWindow()
    {
        if (_webView == 0) { return; }
        var vtbl = *(nint**)_webView;
        var open = (delegate* unmanaged[Stdcall]<nint, int>)vtbl[51];
        _ = open(_webView);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) { return; }
        if (_controller != 0)
        {
            _ = ((delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)_controller)[24])(_controller);
            WebView2EventAdapter.ReleaseCom(_controller);
            _controller = 0;
        }

        if (_webView != 0) { WebView2EventAdapter.ReleaseCom(_webView); _webView = 0; }
        if (_environment != 0) { WebView2EventAdapter.ReleaseCom(_environment); _environment = 0; }
        foreach (var h in _handlers) { h.Dispose(); }
        _handlers.Clear();
    }

    private void AttachController(nint ctrlPtr, bool enableDevTools, Win32Rect bounds)
    {
        _controller = ctrlPtr;
        var ctrlVtbl = *(nint**)ctrlPtr;
        _ = ((delegate* unmanaged[Stdcall]<nint, Win32Rect, int>)ctrlVtbl[6])(ctrlPtr, bounds);
        _ = ((delegate* unmanaged[Stdcall]<nint, int, int>)ctrlVtbl[4])(ctrlPtr, 1);

        nint wvPtr = 0;
        if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)ctrlVtbl[25])(ctrlPtr, &wvPtr) != 0 || wvPtr == 0) { return; }
        _webView = wvPtr;

        var wvVtbl = *(nint**)wvPtr;
        nint settingsPtr = 0;
        if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)wvVtbl[3])(wvPtr, &settingsPtr) == 0 && settingsPtr != 0)
        {
            var sVtbl = *(nint**)settingsPtr;
            _ = ((delegate* unmanaged[Stdcall]<nint, int, int>)sVtbl[4])(settingsPtr, 1);
            _ = ((delegate* unmanaged[Stdcall]<nint, int, int>)sVtbl[6])(settingsPtr, 1);
            _ = ((delegate* unmanaged[Stdcall]<nint, int, int>)sVtbl[12])(settingsPtr, enableDevTools ? 1 : 0);
            _ = ((delegate* unmanaged[Stdcall]<nint, int, int>)sVtbl[14])(settingsPtr, enableDevTools ? 1 : 0);
            WebView2EventAdapter.ReleaseCom(settingsPtr);
        }

        fixed (char* filterPtr = WebView2StaticInterop.ResourceFilterPattern)
        {
            _ = ((delegate* unmanaged[Stdcall]<nint, char*, uint, int>)wvVtbl[57])(wvPtr, filterPtr, 0);
        }

        long token = 0;
        var navHandler = WebView2CallbackHandler.CreateEvent((_, args) => WebView2EventAdapter.HandleNavigationStarting(_owner, args, _freeComStrings, isMainFrame: true));
        var msgHandler = WebView2CallbackHandler.CreateEvent((_, args) => WebView2EventAdapter.HandleWebMessageReceived(_owner, args, _freeComStrings));
        var resHandler = WebView2CallbackHandler.CreateEvent((_, args) => WebView2EventAdapter.HandleWebResourceRequested(_owner, _environment, args, _freeComStrings));
        _handlers.AddRange([navHandler, msgHandler, resHandler]);

        _ = ((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)wvVtbl[7])(wvPtr, navHandler.ComPointer, &token);
        _ = ((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)wvVtbl[34])(wvPtr, msgHandler.ComPointer, &token);
        _ = ((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)wvVtbl[55])(wvPtr, resHandler.ComPointer, &token);
        WebView2NavigationHandlers.AttachAuxiliary(wvPtr, wvVtbl, _owner, _freeComStrings, _handlers);
    }
}
