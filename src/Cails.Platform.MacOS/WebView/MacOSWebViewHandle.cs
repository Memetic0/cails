using System.Text.Json;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.WebView;

/// <summary>
/// macOS <c>WKWebView</c> implementation of <see cref="IWebViewHandle"/>.
/// </summary>
public sealed class MacOSWebViewHandle : IWebViewHandle
{
    private readonly MacOSUiDispatcher _dispatcher;
    private readonly MacOSSchemeTaskTracker _taskTracker = new();
    private readonly string _windowId;
    private nint _nativeHandle;
    private Uri? _currentUri;

    internal MacOSWebViewHandle(MacOSUiDispatcher dispatcher, string windowId, bool enableDevTools, Uri? initialUri = null)
    {
        _dispatcher = dispatcher;
        _windowId = windowId;
        IsDevToolsEnabled = enableDevTools;
        _currentUri = initialUri;
    }

    internal void AttachNativeHandle(nint nativeHandle) => _nativeHandle = nativeHandle;

    internal MacOSSchemeTaskTracker TaskTracker => _taskTracker;

    /// <inheritdoc />
    public Uri? CurrentUri => _currentUri;

    /// <inheritdoc />
    public bool IsDevToolsEnabled { get; }

    /// <inheritdoc />
    public event EventHandler<WebViewMessageReceivedEventArgs>? MessageReceived;
    /// <inheritdoc />
    public event EventHandler<WebViewAssetRequestedEventArgs>? AssetRequestReceived;
    /// <inheritdoc />
    public event EventHandler<WebViewNavigationStartingEventArgs>? NavigationStarting;

    /// <inheritdoc />
    public void Navigate(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        _dispatcher.VerifyAccess();
        _currentUri = uri;
        if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWebViewInterop.Navigate(_nativeHandle, uri.ToString()); }
    }

    /// <inheritdoc />
    public void Reload()
    {
        _dispatcher.VerifyAccess();
        if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWebViewInterop.Reload(_nativeHandle); }
    }

    /// <inheritdoc />
    public void AddDocumentStartScript(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        _dispatcher.VerifyAccess();
        if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWebViewInterop.AddDocumentStartScript(_nativeHandle, script); }
    }

    /// <inheritdoc />
    public ValueTask PostMessageJsonAsync(string json, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        var encoded = JsonEncodedText.Encode(json).Value;
        var js = $"window.__cails_receive&&window.__cails_receive(\"{encoded}\");";
        return _dispatcher.InvokeAsync(() =>
        {
            if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWebViewInterop.EvaluateJavaScript(_nativeHandle, js); }
        }, ct);
    }

    /// <inheritdoc />
    public ValueTask<string?> EvaluateJavaScriptAsync(string script, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(script);
        return _dispatcher.InvokeAsync<string?>(() =>
        {
            if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSWebViewInterop.EvaluateJavaScript(_nativeHandle, script); }
            return null;
        }, ct);
    }

    /// <inheritdoc />
    public void OpenDevTools()
    {
        _dispatcher.VerifyAccess();
        if (!IsDevToolsEnabled) { throw new InvalidOperationException("Developer tools are disabled for this WKWebView."); }
    }

    internal void RaiseMessageReceived(Uri origin, string json)
        => MessageReceived?.Invoke(this, new WebViewMessageReceivedEventArgs(_windowId, origin, json));

    internal bool RaiseNavigationStarting(Uri targetUri, bool isMainFrame)
    {
        var args = new WebViewNavigationStartingEventArgs(_windowId, targetUri, isMainFrame);
        NavigationStarting?.Invoke(this, args);
        return !args.Cancel;
    }

    internal void CancelSchemeTask(nint taskPtr) => _taskTracker.CancelTask(taskPtr);

    internal void DispatchSchemeTask(nint taskPtr, string method, Uri uri)
    {
        _taskTracker.StartTask(taskPtr);
        var request = new WebViewAssetRequest(method, uri, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        var args = new WebViewAssetRequestedEventArgs(_windowId, request);
        AssetRequestReceived?.Invoke(this, args);
        _ = CompleteSchemeTaskAsync(taskPtr, args);
    }

    private async Task CompleteSchemeTaskAsync(nint taskPtr, WebViewAssetRequestedEventArgs args)
    {
        try
        {
            var resp = args.Response
                ?? (args.ResponseProvider is not null
                    ? await args.ResponseProvider(CancellationToken.None).ConfigureAwait(false)
                    : new WebViewAssetResponse(404, "text/plain; charset=utf-8", "Not Found"u8.ToArray()));
            var names = resp.Headers is { Count: > 0 } ? string.Join('\n', resp.Headers.Keys) : null;
            var values = resp.Headers is { Count: > 0 } ? string.Join('\n', resp.Headers.Values) : null;
            _dispatcher.Post(() => CompleteSchemeTask(taskPtr, resp.StatusCode, resp.ContentType, resp.Body.ToArray(), names, values));
        }
        catch
        {
            _dispatcher.Post(() => CompleteSchemeTask(taskPtr, 500, "text/plain", "Internal Error"u8.ToArray(), null, null));
        }
    }

    private unsafe void CompleteSchemeTask(nint taskPtr, int statusCode, string contentType, byte[] data, string? names, string? values)
    {
        if (!_taskTracker.TryCompleteTask(taskPtr) || !OperatingSystem.IsMacOS()) { return; }
        fixed (byte* ptr = data)
        {
            MacOSWebViewInterop.FinishSchemeTask(taskPtr, statusCode, contentType, ptr, data.Length, names, values);
        }
    }
}
