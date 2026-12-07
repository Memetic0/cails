using System.Collections.Concurrent;
using System.Text;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Windows.Dispatching;
using Cails.Platform.Windows.Interop.Types;

namespace Cails.Platform.Windows.WebView;

/// <summary>
/// Windows WebView2 implementation of <see cref="IWebViewHandle"/> using in-memory <c>WebResourceRequested</c>
/// interception on <c>https://cails.localhost/</c> and <c>PostWebMessageAsString</c> messaging.
/// </summary>
public sealed class WindowsWebViewHandle : IWebViewHandle, IDisposable
{
    private readonly WindowsUiDispatcher _dispatcher;
    private readonly string _windowId;
    private readonly ConcurrentQueue<string> _documentStartScripts = new();
    private readonly ConcurrentQueue<string> _outboundMessages = new();
    private WebView2ComBridge? _comBridge;
    private WebView2CallbackHandler? _envHandler;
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
            _comBridge?.Navigate(uri);
        }
    }

    /// <inheritdoc />
    public void Reload()
    {
        _dispatcher.VerifyAccess();
        if (_comBridge is { IsAttached: true }) { _comBridge.Reload(); }
        else if (_currentUri is not null) { Navigate(_currentUri); }
    }

    /// <inheritdoc />
    public void AddDocumentStartScript(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        _dispatcher.VerifyAccess();
        _documentStartScripts.Enqueue(script);
        _comBridge?.AddDocumentStartScript(script);
    }

    /// <inheritdoc />
    public ValueTask PostMessageJsonAsync(string json, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        return _dispatcher.InvokeAsync(() =>
        {
            if (_comBridge is { IsAttached: true }) { _comBridge.PostWebMessageAsString(json); }
            else { _outboundMessages.Enqueue(json); }
        }, ct);
    }

    /// <inheritdoc />
    public async ValueTask<string?> EvaluateJavaScriptAsync(string script, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(script);
        var task = await _dispatcher.InvokeAsync(
            () => _comBridge is { IsAttached: true } ? _comBridge.ExecuteScriptAsync(script) : Task.FromResult<string?>(null),
            ct).ConfigureAwait(false);
        return await task.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void OpenDevTools()
    {
        _dispatcher.VerifyAccess();
        if (!IsDevToolsEnabled) { throw new InvalidOperationException("Developer tools are disabled for this WebView2 instance."); }
        _comBridge?.OpenDevToolsWindow();
    }

    internal void InitializeNativeWebView2(nint hwnd, Win32Rect initialBounds)
    {
        if (hwnd == 0 || !OperatingSystem.IsWindows()) { return; }
        var userData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cails", "WebView2");
        Directory.CreateDirectory(userData);
        _envHandler = WebView2CallbackHandler.CreateCompletion((hr, envPtr) =>
        {
            if (hr == 0 && envPtr != 0) { _ = AttachEnvironmentComPointerAsync(envPtr, hwnd, initialBounds, freeComStrings: true); }
        });

        _ = WebView2StaticInterop.TryCreateEnvironment(userData, _envHandler.ComPointer, out _);
    }

    internal async Task AttachEnvironmentComPointerAsync(nint envPtr, nint hwnd, Win32Rect initialBounds, bool freeComStrings = true)
    {
        var bridge = new WebView2ComBridge(this, freeComStrings);
        await bridge.AttachEnvironmentAsync(envPtr, hwnd, IsDevToolsEnabled, initialBounds).ConfigureAwait(false);
        _comBridge = bridge;
        foreach (var script in _documentStartScripts) { bridge.AddDocumentStartScript(script); }
        if (_currentUri is not null) { bridge.Navigate(_currentUri); }
        while (_outboundMessages.TryDequeue(out var msg)) { bridge.PostWebMessageAsString(msg); }
    }

    internal void ResizeNative(Win32Rect bounds) => _comBridge?.SetBounds(bounds);

    internal bool RaiseNavigationStartingFromNative(Uri targetUri, bool isMainFrame = true)
    {
        var args = new WebViewNavigationStartingEventArgs(_windowId, targetUri, isMainFrame);
        NavigationStarting?.Invoke(this, args);
        return args.Cancel;
    }

    internal void NavigateFromNative(Uri targetUri)
    {
        _currentUri = targetUri;
        _comBridge?.Navigate(targetUri);
    }

    internal async ValueTask<(int StatusCode, string ContentType, string ExtraHeaders, ComMemoryStreamAdapter BodyStream)> HandleWebResourceRequestedWithHeadersAsync(
        string method, Uri uri, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
    {
        var args = new WebViewAssetRequestedEventArgs(_windowId, new WebViewAssetRequest(method, uri, headers));
        AssetRequestReceived?.Invoke(this, args);
        var response = args.Response
            ?? (args.ResponseProvider is not null
                ? await args.ResponseProvider(ct).ConfigureAwait(false)
                : new WebViewAssetResponse(404, "text/plain; charset=utf-8", "Not Found"u8.ToArray()));

        var extra = new StringBuilder();
        if (response.Headers is not null)
        {
            foreach (var (k, v) in response.Headers) { extra.Append("\r\n").Append(k).Append(": ").Append(v); }
        }

        return (response.StatusCode, response.ContentType, extra.ToString(), new ComMemoryStreamAdapter(response.Body));
    }

    internal void RaiseWebMessageReceived(Uri origin, string json)
        => MessageReceived?.Invoke(this, new WebViewMessageReceivedEventArgs(_windowId, origin, json));

    /// <inheritdoc />
    public void Dispose()
    {
        _comBridge?.Dispose();
        _comBridge = null;
        _envHandler?.Dispose();
        _envHandler = null;
    }
}
