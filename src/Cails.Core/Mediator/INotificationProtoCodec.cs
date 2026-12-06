using Cails.Core.Mediator.Types;

namespace Cails.Core.Mediator;

/// <summary>
/// AOT-safe binary Protobuf codec bridging a concrete <see cref="INotification"/> type to a WebView topic name.
/// </summary>
public interface INotificationProtoCodec
{
    /// <summary>Gets the concrete notification CLR type handled by this codec.</summary>
    Type NotificationType { get; }

    /// <summary>Gets the bridge topic string (e.g., <c>task:progress</c>, <c>cails:file-drop</c>).</summary>
    string Topic { get; }

    /// <summary>Encodes a typed <see cref="INotification"/> into raw binary Protobuf bytes.</summary>
    byte[] Encode(INotification notification);

    /// <summary>Decodes raw binary Protobuf bytes into a typed <see cref="INotification"/>.</summary>
    INotification Decode(ReadOnlySpan<byte> protoBytes);

    /// <summary>Invokes all registered <see cref="INotificationHandler{TNotification}"/> services in <paramref name="scopedServices"/>.</summary>
    ValueTask DispatchHandlersAsync(IServiceProvider scopedServices, INotification notification, CancellationToken ct);
}
