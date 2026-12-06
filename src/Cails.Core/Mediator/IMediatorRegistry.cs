using Cails.Core.Mediator.Types;

namespace Cails.Core.Mediator;

/// <summary>
/// Reflection-free, NativeAOT-compatible dispatch table for <see cref="IMediator"/> requests, streams, and notifications.
/// </summary>
public interface IMediatorRegistry
{
    /// <summary>Registers AOT dispatch for <typeparamref name="TRequest"/> returning <typeparamref name="TResponse"/>.</summary>
    void RegisterRequest<TRequest, TResponse>() where TRequest : IRequest<TResponse>;

    /// <summary>Registers AOT stream dispatch for <typeparamref name="TRequest"/> yielding <typeparamref name="TItem"/>.</summary>
    void RegisterStream<TRequest, TItem>() where TRequest : IStreamRequest<TItem>;

    /// <summary>Registers AOT handler fan-out for <typeparamref name="TNotification"/>.</summary>
    void RegisterNotification<TNotification>() where TNotification : INotification;

    /// <summary>Registers a binary Protobuf codec bridging a notification type and WebView topic.</summary>
    void RegisterNotificationCodec(INotificationProtoCodec codec);

    /// <summary>Attempts to resolve a compiled request dispatcher for <paramref name="requestType"/>.</summary>
    bool TryGetRequestDispatcher(Type requestType, out Func<IServiceProvider, object, CancellationToken, ValueTask<object?>>? dispatcher);

    /// <summary>Attempts to resolve a compiled stream dispatcher for <paramref name="requestType"/>.</summary>
    bool TryGetStreamDispatcher(Type requestType, out Func<IServiceProvider, object, CancellationToken, IAsyncEnumerable<object?>>? dispatcher);

    /// <summary>Attempts to resolve a notification Protobuf codec by concrete notification CLR type.</summary>
    bool TryGetCodecByType(Type notificationType, out INotificationProtoCodec? codec);

    /// <summary>Attempts to resolve a notification Protobuf codec by WebView topic string.</summary>
    bool TryGetCodecByTopic(string topic, out INotificationProtoCodec? codec);
}
