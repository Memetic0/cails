using Cails.Core.Mediator.Types;

namespace Cails.Core.Mediator;

/// <summary>
/// First-party NativeAOT Mediator coordinating CQRS requests, pipeline behaviors, async streams,
/// multi-handler domain notifications, and symmetrical binary Protobuf WebView event bridging.
/// </summary>
public interface IMediator
{
    /// <summary>Dispatches a command or query through its <see cref="IPipelineBehavior{TRequest, TResponse}"/> chain and handler.</summary>
    ValueTask<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken ct = default);

    /// <summary>Dispatches a statically typed command or query without requiring prior type-table registration.</summary>
    ValueTask<TResponse> SendAsync<TRequest, TResponse>(TRequest request, CancellationToken ct = default)
        where TRequest : IRequest<TResponse>;

    /// <summary>Streams items from the matching <see cref="IStreamRequestHandler{TRequest, TItem}"/>.</summary>
    IAsyncEnumerable<TItem> CreateStream<TItem>(IStreamRequest<TItem> request, CancellationToken ct = default);

    /// <summary>Streams items from a statically typed <see cref="IStreamRequestHandler{TRequest, TItem}"/>.</summary>
    IAsyncEnumerable<TItem> CreateStream<TRequest, TItem>(TRequest request, CancellationToken ct = default)
        where TRequest : IStreamRequest<TItem>;

    /// <summary>Publishes a typed notification to all C# handlers and broadcasts it to all open WebView windows when bridged.</summary>
    ValueTask PublishAsync<TNotification>(TNotification notification, CancellationToken ct = default)
        where TNotification : INotification;

    /// <summary>Publishes a typed notification to all C# handlers and delivers it exclusively to <paramref name="windowId"/>.</summary>
    ValueTask PublishToWindowAsync<TNotification>(string windowId, TNotification notification, CancellationToken ct = default)
        where TNotification : INotification;

    /// <summary>Publishes a raw binary Protobuf notification payload to subscribers and all windows (or a single window).</summary>
    ValueTask PublishRawAsync(string topic, ReadOnlyMemory<byte> payloadProto, string? targetWindowId = null, CancellationToken ct = default);

    /// <summary>Subscribes a C# callback to raw binary Protobuf notifications matching <paramref name="topic"/>.</summary>
    IDisposable SubscribeRaw(string topic, Action<BridgeNotificationPayload> handler);

    /// <summary>Dispatches an inbound JavaScript binary Protobuf notification to C# handlers and optionally relays to other windows.</summary>
    ValueTask DispatchFromJavaScriptAsync(
        string windowId,
        string topic,
        ReadOnlyMemory<byte> payloadProto,
        string? scope = null,
        CancellationToken ct = default);
}
