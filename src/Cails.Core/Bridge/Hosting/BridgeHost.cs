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
    private readonly ConcurrentDictionary<string, byte> _attachedWindows = new(StringComparer.Ordinal);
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
        DesktopEventForwarder? desktopForwarder = null)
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

        _windowManager.WindowCreated += OnWindowCreated;
        _windowManager.WindowClosed += OnWindowClosed;

        foreach (var existing in _windowManager.All)
        {
            AttachWindow(existing);
        }
    }

    /// <inheritdoc />
    public void AttachWindow(IWindowHandle window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!_attachedWindows.TryAdd(window.Id, 0))
        {
            return;
        }

        var webView = window.WebView;
        _desktopForwarder?.AttachWindow(window);
        if (_dispatcher.CheckAccess())
        {
            webView.AddDocumentStartScript(RuntimeBootstrapScript.GetSource());
        }
        else
        {
            _dispatcher.Post(() => webView.AddDocumentStartScript(RuntimeBootstrapScript.GetSource()));
        }

        webView.NavigationStarting += (_, e) => _navigationPolicy.Evaluate(e);
        webView.AssetRequestReceived += (_, e) => HandleAssetRequest(e);
        webView.MessageReceived += (_, e) => HandleIncomingMessage(webView, e);
    }

    private void OnWindowCreated(object? sender, IWindowHandle window) => AttachWindow(window);

    private void OnWindowClosed(object? sender, IWindowHandle window)
    {
        _attachedWindows.TryRemove(window.Id, out _);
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
            // Never let malformed or oversized frames unwind onto the OS WebView UI callback thread.
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _windowManager.WindowCreated -= OnWindowCreated;
        _windowManager.WindowClosed -= OnWindowClosed;
        _shutdownCts.Cancel();
        _shutdownCts.Dispose();
        _desktopForwarder?.Dispose();
    }
}
