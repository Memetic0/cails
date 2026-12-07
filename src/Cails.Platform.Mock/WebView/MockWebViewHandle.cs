using System.Collections.Concurrent;
using System.Text;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Mock.Dispatching;

namespace Cails.Platform.Mock.WebView;

/// <summary>
/// Headless in-memory WebView simulator for testing custom scheme asset interception and bridge IPC.
/// </summary>
public sealed class MockWebViewHandle : IWebViewHandle
{
    private readonly MockUiDispatcher _dispatcher;
    private readonly string _windowId;
    private readonly ConcurrentQueue<string> _documentStartScripts = new();
    private readonly ConcurrentQueue<string> _sentMessagesToJs = new();
    private readonly ConcurrentQueue<string> _evaluatedScripts = new();
    private Uri? _currentUri;
    private int _reloadCount;
    private int _devToolsOpenCount;

    internal MockWebViewHandle(MockUiDispatcher dispatcher, string windowId, bool enableDevTools, Uri? initialUri)
    {
        _dispatcher = dispatcher;
        _windowId = windowId;
        IsDevToolsEnabled = enableDevTools;
        _currentUri = initialUri;
    }

    /// <inheritdoc />
    public Uri? CurrentUri => _currentUri;

    /// <inheritdoc />
    public bool IsDevToolsEnabled { get; }

    /// <summary>Gets the document-start scripts registered on this mock WebView.</summary>
    public IReadOnlyList<string> DocumentStartScripts => _documentStartScripts.ToArray();

    /// <summary>Gets all JSON messages sent from C# to JavaScript.</summary>
    public IReadOnlyList<string> SentMessagesToJs => _sentMessagesToJs.ToArray();

    /// <summary>Clears the recorded outbound messages queue for high-volume stress testing.</summary>
    public void ClearSentMessages() => _sentMessagesToJs.Clear();

    /// <summary>Gets all JavaScript snippets evaluated via <see cref="EvaluateJavaScriptAsync"/>.</summary>
    public IReadOnlyList<string> EvaluatedScripts => _evaluatedScripts.ToArray();

    /// <summary>Gets the number of times <see cref="Reload"/> was invoked.</summary>
    public int ReloadCount => Volatile.Read(ref _reloadCount);

    /// <summary>Gets the number of times <see cref="OpenDevTools"/> was invoked while enabled.</summary>
    public int DevToolsOpenCount => Volatile.Read(ref _devToolsOpenCount);

    /// <summary>Gets or sets an optional custom evaluator returning simulated JavaScript results.</summary>
    public Func<string, string?>? JavaScriptEvaluator { get; set; }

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

        var navArgs = new WebViewNavigationStartingEventArgs(_windowId, uri, isMainFrame: true);
        NavigationStarting?.Invoke(this, navArgs);
        if (!navArgs.Cancel)
        {
            _currentUri = uri;
        }
    }

    /// <inheritdoc />
    public void Reload()
    {
        _dispatcher.VerifyAccess();
        Interlocked.Increment(ref _reloadCount);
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
        return _dispatcher.InvokeAsync(() => _sentMessagesToJs.Enqueue(json), ct);
    }

    /// <inheritdoc />
    public ValueTask<string?> EvaluateJavaScriptAsync(string script, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(script);
        return _dispatcher.InvokeAsync(() =>
        {
            _evaluatedScripts.Enqueue(script);
            return JavaScriptEvaluator is not null ? JavaScriptEvaluator(script) : null;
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

        Interlocked.Increment(ref _devToolsOpenCount);
    }

    /// <summary>Simulates a message posted from JavaScript to the C# host over the native bridge.</summary>
    public ValueTask SimulateJsMessageAsync(string json, Uri? sourceOrigin = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        var origin = sourceOrigin ?? _currentUri ?? new Uri("cails://app/");
        return _dispatcher.InvokeAsync(
            () => MessageReceived?.Invoke(this, new WebViewMessageReceivedEventArgs(_windowId, origin, json)),
            ct);
    }

    /// <summary>Simulates the WebView requesting a custom-scheme resource from <see cref="AssetRequestReceived"/>.</summary>
    public async ValueTask<WebViewAssetResponse> SimulateAssetFetchAsync(
        WebViewAssetRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var args = new WebViewAssetRequestedEventArgs(_windowId, request);
        await _dispatcher.InvokeAsync(() => AssetRequestReceived?.Invoke(this, args), ct).ConfigureAwait(false);

        if (args.Response is not null)
        {
            return args.Response;
        }

        if (args.ResponseProvider is not null)
        {
            return await args.ResponseProvider(ct).ConfigureAwait(false);
        }

        return new WebViewAssetResponse(404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not Found"));
    }
}
