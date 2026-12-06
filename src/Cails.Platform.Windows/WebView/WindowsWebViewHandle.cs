using System.Collections.Concurrent;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Windows.Dispatching;

namespace Cails.Platform.Windows.WebView;

/// <summary>
/// Windows WebView2 implementation of <see cref="IWebViewHandle"/> using in-memory <c>WebResourceRequested</c>
/// interception on <c>https://cails.localhost/</c> and <c>PostWebMessageAsJson</c> messaging.
/// </summary>
public sealed class WindowsWebViewHandle : IWebViewHandle
{
    private readonly WindowsUiDispatcher _dispatcher;
    private readonly string _windowId;
    private readonly ConcurrentQueue<string> _documentStartScripts = new();
    private readonly ConcurrentQueue<string> _outboundMessages = new();
    private Uri? _currentUri;

    internal WindowsWebViewHandle(WindowsUiDispatcher dispatcher, string windowId, bool enableDevTools)
    {
        _dispatcher = dispatcher;
        _windowId = windowId;
        IsDevToolsEnabled = enableDevTools;
    }

    /// <inheritdoc />
    public Uri? CurrentUri => _currentUri;

    /// <inheritdoc />
    public bool IsDevToolsEnabled { get; }

    /// <summary>Gets scripts queued via <see cref="AddDocumentStartScript"/> for <c>AddScriptToExecuteOnDocumentCreated</c>.</summary>
    public IReadOnlyCollection<string> DocumentStartScripts => [.. _documentStartScripts];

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
        var args = new WebViewNavigationStartingEventArgs(_windowId, uri, isMainFrame: true);
        NavigationStarting?.Invoke(this, args);
        if (!args.Cancel)
        {
            _currentUri = uri;
        }
    }

    /// <inheritdoc />
    public void Reload()
    {
        _dispatcher.VerifyAccess();
        if (_currentUri is not null)
        {
            Navigate(_currentUri);
        }
    }

    /// <inheritdoc />
    public void AddDocumentStartScript(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        _dispatcher.VerifyAccess();
        _documentStartScripts.Enqueue(script);
    }

    /// <inheritdoc />
    public ValueTask PostMessageJsonAsync(string json, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        return _dispatcher.InvokeAsync(() => _outboundMessages.Enqueue(json), ct);
    }

    /// <inheritdoc />
    public ValueTask<string?> EvaluateJavaScriptAsync(string script, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(script);
        return _dispatcher.InvokeAsync<string?>(() => null, ct);
    }

    /// <inheritdoc />
    public void OpenDevTools()
    {
        _dispatcher.VerifyAccess();
        if (!IsDevToolsEnabled)
        {
            throw new InvalidOperationException("Developer tools are disabled for this WebView2 instance.");
        }
    }

    /// <summary>
    /// Creates an unmanaged COM <c>IStream</c> backed by the response bytes from <see cref="AssetRequestReceived"/>.
    /// </summary>
    internal async ValueTask<(int StatusCode, string ContentType, ComMemoryStreamAdapter BodyStream)> HandleWebResourceRequestedAsync(
        string method, Uri uri, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
    {
        var request = new WebViewAssetRequest(method, uri, headers);
        var args = new WebViewAssetRequestedEventArgs(_windowId, request);
        AssetRequestReceived?.Invoke(this, args);

        var response = args.Response
            ?? (args.ResponseProvider is not null
                ? await args.ResponseProvider(ct).ConfigureAwait(false)
                : new WebViewAssetResponse(404, "text/plain; charset=utf-8", "Not Found"u8.ToArray()));

        return (response.StatusCode, response.ContentType, new ComMemoryStreamAdapter(response.Body));
    }

    internal void RaiseWebMessageReceived(Uri origin, string json)
        => MessageReceived?.Invoke(this, new WebViewMessageReceivedEventArgs(_windowId, origin, json));
}
