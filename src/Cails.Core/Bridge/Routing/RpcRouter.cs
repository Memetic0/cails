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
/// Reflection-free <see cref="IRpcRouter"/> dispatching binary Protobuf unary and server-streaming gRPC calls inside per-call DI scopes.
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
        GrpcEnvelopePayload frame,
        string windowId,
        Uri origin,
        IWebViewHandle webView,
        CancellationToken hostToken = default)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (frame.Kind == GrpcWireKind.Cancel && !string.IsNullOrWhiteSpace(frame.Id))
        {
            _activeCalls.TryCancel(windowId, frame.Id);
            return;
        }

        if (frame.Kind is not (GrpcWireKind.UnaryCall or GrpcWireKind.ServerStreamCall) || string.IsNullOrWhiteSpace(frame.Id))
        {
            return;
        }

        var callId = frame.Id;
        var path = frame.Path ?? string.Empty;

        if (!_registry.TryGetByPath(path, out var invoker) || invoker is null)
        {
            var err = new GrpcErrorPayload(GrpcStatusCode.Unimplemented, "UNKNOWN_METHOD", $"gRPC method '{path}' is not registered.");
            await SafePostAsync(webView, GrpcEnvelopePayload.CreateTrailers(callId, err)).ConfigureAwait(false);
            return;
        }

        try
        {
            using var tracking = _activeCalls.Track(callId, windowId, hostToken);
            await using var scope = _rootServices.CreateAsyncScope();

            var context = new CallContext(callId, windowId, origin, scope.ServiceProvider, tracking.Token);
            var requestProto = frame.UnpackMessageBytes();

            if (invoker.IsStreaming || frame.Kind == GrpcWireKind.ServerStreamCall)
            {
                await _streamDispatcher.DispatchAsync(invoker, requestProto, context, webView).ConfigureAwait(false);
                return;
            }

            var resultProto = await invoker.InvokeAsync(requestProto, context).ConfigureAwait(false);
            await SafePostAsync(webView, GrpcEnvelopePayload.CreateUnaryReply(callId, resultProto.Span)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (ex is not CailsException && ex is not OperationCanceledException)
            {
                _logger.RpcInvocationFailed(invoker.ServiceName, invoker.MethodName, callId, ex);
            }

            var mapped = _exceptionMapper.Map(ex);
            await SafePostAsync(webView, GrpcEnvelopePayload.CreateTrailers(callId, mapped)).ConfigureAwait(false);
        }
    }

    private static async ValueTask SafePostAsync(IWebViewHandle webView, GrpcEnvelopePayload frame)
    {
        try
        {
            await webView.PostMessageJsonAsync(GrpcEnvelopeCodec.Serialize(frame), CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Window or dispatcher disposed while response was in flight.
        }
    }
}
