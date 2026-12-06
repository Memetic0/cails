using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Mediator.Types;
using Cails.Core.Windowing;
using Microsoft.Extensions.DependencyInjection;

namespace Cails.Core.Mediator;

/// <summary>
/// Default zero-reflection, DI-scoped <see cref="IMediator"/> implementation bridging C# handlers and WebView windows via binary Protobuf frames.
/// </summary>
public sealed class CailsMediator : IMediator
{
    private readonly IServiceProvider _rootServices;
    private readonly IMediatorRegistry _registry;
    private readonly IWindowManager? _windowManager;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, Action<BridgeNotificationPayload>>> _rawSubscribers = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="CailsMediator"/> class.</summary>
    public CailsMediator(IServiceProvider rootServices, IMediatorRegistry registry, IWindowManager? windowManager = null)
    {
        _rootServices = rootServices ?? throw new ArgumentNullException(nameof(rootServices));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _windowManager = windowManager;
    }

    /// <inheritdoc />
    public async ValueTask<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reqType = request.GetType();
        if (!_registry.TryGetRequestDispatcher(reqType, out var dispatcher) || dispatcher is null)
        {
            throw new InvalidOperationException($"No Mediator request handler is registered for '{reqType.FullName}'.");
        }

        await using var scope = _rootServices.CreateAsyncScope();
        var boxed = await dispatcher(scope.ServiceProvider, request, ct).ConfigureAwait(false);
        return (TResponse)boxed!;
    }

    /// <inheritdoc />
    public async ValueTask<TResponse> SendAsync<TRequest, TResponse>(TRequest request, CancellationToken ct = default)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var scope = _rootServices.CreateAsyncScope();
        return await MediatorRegistry.ExecutePipelineAsync<TRequest, TResponse>(scope.ServiceProvider, request, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<TItem> CreateStream<TItem>(
        IStreamRequest<TItem> request,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reqType = request.GetType();
        if (!_registry.TryGetStreamDispatcher(reqType, out var dispatcher) || dispatcher is null)
        {
            throw new InvalidOperationException($"No Mediator stream handler is registered for '{reqType.FullName}'.");
        }

        await foreach (var boxed in dispatcher(_rootServices, request, ct).WithCancellation(ct).ConfigureAwait(false))
        {
            yield return (TItem)boxed!;
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<TItem> CreateStream<TRequest, TItem>(
        TRequest request,
        [EnumeratorCancellation] CancellationToken ct = default)
        where TRequest : IStreamRequest<TItem>
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var scope = _rootServices.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<IStreamRequestHandler<TRequest, TItem>>();
        await foreach (var item in handler.HandleStreamAsync(request, ct).WithCancellation(ct).ConfigureAwait(false))
        {
            yield return item;
        }
    }

    /// <inheritdoc />
    public ValueTask PublishAsync<TNotification>(TNotification notification, CancellationToken ct = default)
        where TNotification : INotification => PublishCoreAsync(notification, targetWindowId: null, ct);

    /// <inheritdoc />
    public ValueTask PublishToWindowAsync<TNotification>(string windowId, TNotification notification, CancellationToken ct = default)
        where TNotification : INotification
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);
        return PublishCoreAsync(notification, windowId, ct);
    }

    /// <inheritdoc />
    public async ValueTask PublishRawAsync(string topic, ReadOnlyMemory<byte> payloadProto, string? targetWindowId = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        NotifyRawSubscribers(new BridgeNotificationPayload(topic, payloadProto, null, targetWindowId));
        await SendToWindowsAsync(topic, payloadProto, targetWindowId, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public IDisposable SubscribeRaw(string topic, Action<BridgeNotificationPayload> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(handler);
        var id = Guid.NewGuid();
        var bucket = _rawSubscribers.GetOrAdd(topic, static _ => new ConcurrentDictionary<Guid, Action<BridgeNotificationPayload>>());
        bucket[id] = handler;
        return new MediatorSubscriptionHandle(() => { if (_rawSubscribers.TryGetValue(topic, out var b)) { b.TryRemove(id, out _); } });
    }

    /// <inheritdoc />
    public async ValueTask DispatchFromJavaScriptAsync(
        string windowId,
        string topic,
        ReadOnlyMemory<byte> payloadProto,
        string? scope = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        NotifyRawSubscribers(new BridgeNotificationPayload(topic, payloadProto, windowId, scope));

        if (_registry.TryGetCodecByTopic(topic, out var codec) && codec is not null)
        {
            var decoded = codec.Decode(payloadProto.Span);
            await using var diScope = _rootServices.CreateAsyncScope();
            await codec.DispatchHandlersAsync(diScope.ServiceProvider, decoded, ct).ConfigureAwait(false);
        }

        if (string.Equals(scope, "*", StringComparison.Ordinal)) { await SendToWindowsAsync(topic, payloadProto, null, ct).ConfigureAwait(false); }
        else if (!string.IsNullOrWhiteSpace(scope) && !string.Equals(scope, "backend", StringComparison.OrdinalIgnoreCase))
        {
            await SendToWindowsAsync(topic, payloadProto, scope, ct).ConfigureAwait(false);
        }
    }

    private async ValueTask PublishCoreAsync<TNotification>(TNotification notification, string? targetWindowId, CancellationToken ct)
        where TNotification : INotification
    {
        ArgumentNullException.ThrowIfNull(notification);
        await using (var scope = _rootServices.CreateAsyncScope())
        {
            foreach (var h in scope.ServiceProvider.GetServices<INotificationHandler<TNotification>>()) { await h.HandleAsync(notification, ct).ConfigureAwait(false); }
        }
        if (_registry.TryGetCodecByType(typeof(TNotification), out var codec) && codec is not null)
        {
            await PublishRawAsync(codec.Topic, codec.Encode(notification), targetWindowId, ct).ConfigureAwait(false);
        }
    }

    private async ValueTask SendToWindowsAsync(string topic, ReadOnlyMemory<byte> payloadProto, string? targetWindowId, CancellationToken ct)
    {
        if (_windowManager is null) { return; }
        var wire = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateNotification(topic, payloadProto.Span, targetWindowId));
        if (!string.IsNullOrWhiteSpace(targetWindowId))
        {
            if (_windowManager.TryGet(targetWindowId, out var win) && win is not null) { await win.WebView.PostMessageJsonAsync(wire, ct).ConfigureAwait(false); }
            return;
        }
        foreach (var window in _windowManager.All) { await window.WebView.PostMessageJsonAsync(wire, ct).ConfigureAwait(false); }
    }

    private void NotifyRawSubscribers(BridgeNotificationPayload payload)
    {
        if (!_rawSubscribers.TryGetValue(payload.Topic, out var bucket)) { return; }
        foreach (var (_, handler) in bucket) { handler(payload); }
    }
}
