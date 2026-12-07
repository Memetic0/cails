using System.Collections.Concurrent;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Core.Bridge.Bootstrap;
using Cails.Core.Bridge.Cancellation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Bridge.Routing;
using Cails.Core.Desktop;
using Cails.Core.Mediator;
using Cails.Core.Security;
using Cails.Core.Security.Types;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Abstractions.Windowing;

namespace Cails.Core.Bridge.Hosting;

/// <summary>
/// Default <see cref="IBridgeHost"/> automatically wiring every window managed by <see cref="IWindowManager"/>
/// to the in-memory asset pipeline, security guards, binary gRPC router, Mediator notifications, and cancellation cleanup.
/// </summary>
public sealed class BridgeHost : IBridgeHost
{
    private readonly IWindowManager _windowManager;
    private readonly IUiDispatcher _dispatcher;
    private readonly IAssetPipeline _assetPipeline;
    private readonly IBridgeSecurityGuard _securityGuard;
    private readonly INavigationPolicy _navigationPolicy;
    private readonly IRpcRouter _rpcRouter;
    private readonly IMediator _mediator;
    private readonly IActiveCallTracker _activeCalls;
    private readonly DesktopEventForwarder? _desktopForwarder;
    private readonly CailsSecurityOptions? _securityOptions;
    private readonly ConcurrentDictionary<string, (IWebViewHandle WebView, EventHandler<WebViewNavigationStartingEventArgs> Nav, EventHandler<WebViewAssetRequestedEventArgs> Asset, EventHandler<WebViewMessageReceivedEventArgs> Msg)> _attachedWindows = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _shutdownCts = new();
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="BridgeHost"/> class.</summary>
    public BridgeHost(
        IWindowManager windowManager,
        IUiDispatcher dispatcher,
        IAssetPipeline assetPipeline,
        IBridgeSecurityGuard securityGuard,
        INavigationPolicy navigationPolicy,
        IRpcRouter rpcRouter,
        IMediator mediator,
        IActiveCallTracker activeCalls,
        DesktopEventForwarder? desktopForwarder = null,
        CailsSecurityOptions? securityOptions = null)
    {
        _windowManager = windowManager ?? throw new ArgumentNullException(nameof(windowManager));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _assetPipeline = assetPipeline ?? throw new ArgumentNullException(nameof(assetPipeline));
        _securityGuard = securityGuard ?? throw new ArgumentNullException(nameof(securityGuard));
        _navigationPolicy = navigationPolicy ?? throw new ArgumentNullException(nameof(navigationPolicy));
        _rpcRouter = rpcRouter ?? throw new ArgumentNullException(nameof(rpcRouter));
        _mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));
        _activeCalls = activeCalls ?? throw new ArgumentNullException(nameof(activeCalls));
        _desktopForwarder = desktopForwarder;
        _securityOptions = securityOptions;

        _windowManager.WindowCreated += OnWindowCreated;
        _windowManager.WindowClosed += OnWindowClosed;

        foreach (var existing in _windowManager.All) { AttachWindow(existing); }
    }

    /// <inheritdoc />
    public void AttachWindow(IWindowHandle window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (Volatile.Read(ref _disposed) != 0) { return; }

        var webView = window.WebView;
        EventHandler<WebViewNavigationStartingEventArgs> onNav = (_, e) => _navigationPolicy.Evaluate(e);
        EventHandler<WebViewAssetRequestedEventArgs> onAsset = (_, e) => HandleAssetRequest(e);
        EventHandler<WebViewMessageReceivedEventArgs> onMsg = (_, e) => HandleIncomingMessage(webView, e);

        if (!_attachedWindows.TryAdd(window.Id, (webView, onNav, onAsset, onMsg))) { return; }

        _desktopForwarder?.AttachWindow(window);
        var bootstrap = RuntimeBootstrapScript.GetSource(_securityOptions?.AllowedMessageOrigins);
        if (_dispatcher.CheckAccess()) { webView.AddDocumentStartScript(bootstrap); }
        else { _dispatcher.Post(() => webView.AddDocumentStartScript(bootstrap)); }

        webView.NavigationStarting += onNav;
        webView.AssetRequestReceived += onAsset;
        webView.MessageReceived += onMsg;
    }

    private void OnWindowCreated(object? sender, IWindowHandle window) => AttachWindow(window);

    private void OnWindowClosed(object? sender, IWindowHandle window)
    {
        if (_attachedWindows.TryRemove(window.Id, out var sub)) { Detach(sub); }
        _activeCalls.CancelWindowCalls(window.Id);
    }

    private void HandleAssetRequest(WebViewAssetRequestedEventArgs args)
    {
        args.ResponseProvider = async ct =>
        {
            var response = await _assetPipeline
                .HandleAsync(AssetRequest.FromWebViewRequest(args.Request), ct)
                .ConfigureAwait(false);
            return response.ToWebViewResponse();
        };
    }

    private void HandleIncomingMessage(IWebViewHandle webView, WebViewMessageReceivedEventArgs args)
    {
        if (Volatile.Read(ref _disposed) != 0) { return; }

        try
        {
            if (!_securityGuard.IsOriginAllowed(args.WindowId, args.SourceOrigin)) { return; }

            var frame = GrpcEnvelopeCodec.Deserialize(args.MessageJson);
            var ct = _shutdownCts.Token;

            if (frame.Kind == GrpcWireKind.Notification && !string.IsNullOrWhiteSpace(frame.Path))
            {
                var payloadProto = frame.UnpackMessageBytes();
                _ = Task.Run(async () =>
                {
                    try { await _mediator.DispatchFromJavaScriptAsync(args.WindowId, frame.Path, payloadProto, frame.Scope, ct).ConfigureAwait(false); }
                    catch { /* Prevent unobserved async exceptions on background mediator dispatch. */ }
                });
                return;
            }

            _ = Task.Run(async () =>
            {
                try { await _rpcRouter.HandleFrameAsync(frame, args.WindowId, args.SourceOrigin, webView, ct).ConfigureAwait(false); }
                catch { /* Prevent unobserved async exceptions during shutdown or transport teardown. */ }
            });
        }
        catch
        {
            // Never let malformed frames or post-dispose token access unwind onto the OS UI callback thread.
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) { return; }

        _windowManager.WindowCreated -= OnWindowCreated;
        _windowManager.WindowClosed -= OnWindowClosed;
        foreach (var kv in _attachedWindows.ToArray())
        {
            if (_attachedWindows.TryRemove(kv.Key, out var sub)) { Detach(sub); }
        }

        _shutdownCts.Cancel();
        _shutdownCts.Dispose();
        _desktopForwarder?.Dispose();
    }

    private static void Detach((IWebViewHandle WebView, EventHandler<WebViewNavigationStartingEventArgs> Nav, EventHandler<WebViewAssetRequestedEventArgs> Asset, EventHandler<WebViewMessageReceivedEventArgs> Msg) sub)
    {
        sub.WebView.NavigationStarting -= sub.Nav;
        sub.WebView.AssetRequestReceived -= sub.Asset;
        sub.WebView.MessageReceived -= sub.Msg;
    }
}
