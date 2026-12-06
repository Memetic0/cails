using Cails.Core.Bridge.Protobuf;
using Cails.Core.Mediator.Types;
using Microsoft.Extensions.DependencyInjection;

namespace Cails.Core.Mediator;

/// <summary>
/// Generic AOT-safe <see cref="INotificationProtoCodec"/> backed by compiled Protobuf encoder/decoder delegates.
/// </summary>
/// <typeparam name="TNotification">Concrete notification type.</typeparam>
public sealed class DelegateNotificationProtoCodec<TNotification> : INotificationProtoCodec
    where TNotification : INotification
{
    private readonly Action<ProtoWriter, TNotification> _encode;
    private readonly Func<ReadOnlyMemory<byte>, TNotification> _decode;

    /// <summary>Initializes a new instance of <see cref="DelegateNotificationProtoCodec{TNotification}"/>.</summary>
    public DelegateNotificationProtoCodec(
        string topic,
        Action<ProtoWriter, TNotification> encode,
        Func<ReadOnlyMemory<byte>, TNotification> decode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        Topic = topic;
        _encode = encode ?? throw new ArgumentNullException(nameof(encode));
        _decode = decode ?? throw new ArgumentNullException(nameof(decode));
    }

    /// <inheritdoc />
    public Type NotificationType => typeof(TNotification);

    /// <inheritdoc />
    public string Topic { get; }

    /// <inheritdoc />
    public byte[] Encode(INotification notification)
    {
        var writer = new ProtoWriter(64);
        _encode(writer, (TNotification)notification);
        return writer.ToArray();
    }

    /// <inheritdoc />
    public INotification Decode(ReadOnlySpan<byte> protoBytes) => _decode(protoBytes.ToArray());

    /// <inheritdoc />
    public async ValueTask DispatchHandlersAsync(IServiceProvider scopedServices, INotification notification, CancellationToken ct)
    {
        var typed = (TNotification)notification;
        foreach (var handler in scopedServices.GetServices<INotificationHandler<TNotification>>())
        {
            await handler.HandleAsync(typed, ct).ConfigureAwait(false);
        }
    }
}
