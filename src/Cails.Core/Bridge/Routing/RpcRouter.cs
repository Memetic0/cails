using System.Text.Json;
using Cails.Core.Bridge.Cancellation;
using Cails.Core.Bridge.Errors;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Bridge.Streaming;
using Cails.Core.Diagnostics;
using Cails.Core.Exceptions;
using Cails.Platform.Abstractions.WebView;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cails.Core.Bridge.Routing;

/// <summary>
/// Reflection-free <see cref="IRpcRouter"/> dispatching unary and streaming RPC calls inside per-call DI scopes.
/// </summary>
public sealed class RpcRouter : IRpcRouter
{
    private readonly IServiceProvider _rootServices;
    private readonly IServiceInvokerRegistry _registry;
    private readonly IActiveCallTracker _activeCalls;
    private readonly IBridgeExceptionMapper _exceptionMapper;
    private readonly IStreamDispatcher _streamDispatcher;
    private readonly ILogger<RpcRouter> _logger;

    /// <summary>Initializes a new instance of the <see cref="RpcRouter"/> class.</summary>
    public RpcRouter(
        IServiceProvider rootServices,
        IServiceInvokerRegistry registry,
        IActiveCallTracker activeCalls,
        IBridgeExceptionMapper exceptionMapper,
        IStreamDispatcher streamDispatcher,
        ILogger<RpcRouter> logger)
    {
        _rootServices = rootServices ?? throw new ArgumentNullException(nameof(rootServices));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _activeCalls = activeCalls ?? throw new ArgumentNullException(nameof(activeCalls));
        _exceptionMapper = exceptionMapper ?? throw new ArgumentNullException(nameof(exceptionMapper));
        _streamDispatcher = streamDispatcher ?? throw new ArgumentNullException(nameof(streamDispatcher));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task HandleFrameAsync(
        WireFramePayload frame,
        string windowId,
        Uri origin,
        IWebViewHandle webView,
        CancellationToken hostToken = default)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (frame.Kind == WireFrameKind.Cancel && !string.IsNullOrWhiteSpace(frame.Id))
        {
            _activeCalls.TryCancel(frame.Id);
            return;
        }

        if (frame.Kind != WireFrameKind.Call || string.IsNullOrWhiteSpace(frame.Id))
        {
            return;
        }

        var callId = frame.Id;
        var serviceName = frame.Service ?? string.Empty;
        var methodName = frame.Method ?? string.Empty;

        if (!_registry.TryGet(serviceName, methodName, out var invoker) || invoker is null)
        {
            var err = new WireErrorPayload("UNKNOWN_METHOD", $"Service method '{serviceName}.{methodName}' is not registered.");
            await SafePostAsync(webView, WireFramePayload.CreateError(callId, err)).ConfigureAwait(false);
            return;
        }

        using var tracking = _activeCalls.Track(callId, windowId, hostToken);
        await using var scope = _rootServices.CreateAsyncScope();

        var context = new CallContext(callId, windowId, origin, scope.ServiceProvider, tracking.Token);
        var args = frame.Args ?? EmptyArgs();

        if (invoker.IsStreaming)
        {
            await _streamDispatcher.DispatchAsync(invoker, args, context, webView).ConfigureAwait(false);
            return;
        }

        try
        {
            var result = await invoker.InvokeAsync(args, context).ConfigureAwait(false);
            await SafePostAsync(webView, WireFramePayload.CreateReply(callId, result)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (ex is not CailsException && ex is not OperationCanceledException)
            {
                _logger.RpcInvocationFailed(serviceName, methodName, callId, ex);
            }

            var mapped = _exceptionMapper.Map(ex);
            await SafePostAsync(webView, WireFramePayload.CreateError(callId, mapped)).ConfigureAwait(false);
        }
    }

    private static async ValueTask SafePostAsync(IWebViewHandle webView, WireFramePayload frame)
    {
        try
        {
            await webView.PostMessageJsonAsync(WireFrameCodec.Serialize(frame), CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Window or dispatcher disposed while response was in flight.
        }
    }

    private static JsonElement EmptyArgs()
    {
        using var doc = JsonDocument.Parse("[]");
        return doc.RootElement.Clone();
    }
}
