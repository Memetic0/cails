using System.Collections.Concurrent;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Core.Bridge.Bootstrap;
using Cails.Core.Bridge.Cancellation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Bridge.Routing;
using Cails.Core.Desktop;
using Cails.Core.Events;
using Cails.Core.Security;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Abstractions.WebView;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Abstractions.Windowing;

namespace Cails.Core.Bridge.Hosting;

/// <summary>
/// Default <see cref="IBridgeHost"/> automatically wiring every window managed by <see cref="IWindowManager"/>
/// to the in-memory asset pipeline, security guards, RPC router, event bus, and cancellation cleanup.
/// </summary>
public sealed class BridgeHost : IBridgeHost
{
    private readonly IWindowManager _windowManager;
    private readonly IUiDispatcher _dispatcher;
    private readonly IAssetPipeline _assetPipeline;
    private readonly IBridgeSecurityGuard _securityGuard;
    private readonly INavigationPolicy _navigationPolicy;
    private readonly IRpcRouter _rpcRouter;
    private readonly IEventBus _eventBus;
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
        IEventBus eventBus,
        IActiveCallTracker activeCalls,
        DesktopEventForwarder? desktopForwarder = null)
    {
        _windowManager = windowManager ?? throw new ArgumentNullException(nameof(windowManager));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _assetPipeline = assetPipeline ?? throw new ArgumentNullException(nameof(assetPipeline));
        _securityGuard = securityGuard ?? throw new ArgumentNullException(nameof(securityGuard));
        _navigationPolicy = navigationPolicy ?? throw new ArgumentNullException(nameof(navigationPolicy));
        _rpcRouter = rpcRouter ?? throw new ArgumentNullException(nameof(rpcRouter));
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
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
        if (!_securityGuard.IsOriginAllowed(args.WindowId, args.SourceOrigin))
        {
            return;
        }

        WireFramePayload frame;
        try
        {
            frame = WireFrameCodec.Deserialize(args.MessageJson);
        }
        catch (FormatException)
        {
            return;
        }
        catch (System.Text.Json.JsonException)
        {
            return;
        }

        if (frame.Kind == WireFrameKind.Event && !string.IsNullOrWhiteSpace(frame.Name))
        {
            _ = Task.Run(() => _eventBus.DispatchFromJavaScriptAsync(
                args.WindowId,
                frame.Name,
                frame.Data ?? default,
                frame.Scope,
                _shutdownCts.Token));
            return;
        }

        _ = Task.Run(() => _rpcRouter.HandleFrameAsync(
            frame,
            args.WindowId,
            args.SourceOrigin,
            webView,
            _shutdownCts.Token));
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
