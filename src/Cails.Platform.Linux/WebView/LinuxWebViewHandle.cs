using System.Text.Json;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;

namespace Cails.Platform.Linux.WebView;

/// <summary>
/// WebKit2GTK 4.1 implementation of <see cref="IWebViewHandle"/>.
/// </summary>
public sealed class LinuxWebViewHandle : IWebViewHandle
{
    private readonly LinuxUiDispatcher _dispatcher;
    private readonly string _windowId;
    private nint _nativeHandle;
    private Uri? _currentUri;

    internal LinuxWebViewHandle(LinuxUiDispatcher dispatcher, string windowId, bool enableDevTools, Uri? initialUri = null)
    {
        _dispatcher = dispatcher;
        _windowId = windowId;
        IsDevToolsEnabled = enableDevTools;
        _currentUri = initialUri;
    }

    internal void AttachNativeHandle(nint nativeHandle) => _nativeHandle = nativeHandle;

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
        LinuxWebKitInterop.Navigate(_nativeHandle, uri.ToString());
    }

    /// <inheritdoc />
    public void Reload()
    {
        _dispatcher.VerifyAccess();
        LinuxWebKitInterop.Reload(_nativeHandle);
    }

    /// <inheritdoc />
    public void AddDocumentStartScript(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        _dispatcher.VerifyAccess();
        LinuxWebKitInterop.AddDocumentStartScript(_nativeHandle, script);
    }

    /// <inheritdoc />
    public ValueTask PostMessageJsonAsync(string json, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        var encodedArg = JsonEncodedText.Encode(json).Value;
        var js = $"window.__cails_receive&&window.__cails_receive(\"{encodedArg}\");";
        return _dispatcher.InvokeAsync(() => LinuxWebKitInterop.EvaluateJavaScript(_nativeHandle, js), ct);
    }

    /// <inheritdoc />
    public ValueTask<string?> EvaluateJavaScriptAsync(string script, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(script);
        return _dispatcher.InvokeAsync<string?>(() =>
        {
            LinuxWebKitInterop.EvaluateJavaScript(_nativeHandle, script);
            return null;
        }, ct);
    }

    /// <inheritdoc />
    public void OpenDevTools()
    {
        _dispatcher.VerifyAccess();
        if (!IsDevToolsEnabled)
        {
            throw new InvalidOperationException("Developer tools are disabled for this WebView.");
        }

        LinuxWebKitInterop.OpenDevTools(_nativeHandle);
    }

    internal void RaiseMessageReceived(Uri origin, string json)
        => MessageReceived?.Invoke(this, new WebViewMessageReceivedEventArgs(_windowId, origin, json));

    internal bool RaiseNavigationStarting(Uri targetUri, bool isMainFrame)
    {
        var args = new WebViewNavigationStartingEventArgs(_windowId, targetUri, isMainFrame);
        NavigationStarting?.Invoke(this, args);
        return !args.Cancel;
    }

    internal void RaiseAssetRequest(WebViewAssetRequestedEventArgs args)
        => AssetRequestReceived?.Invoke(this, args);
}
