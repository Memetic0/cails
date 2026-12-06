namespace Cails.Core.Bridge.Protocol.Types;

/// <summary>
/// Discriminates the multiplexed binary gRPC bridge envelope frame kinds.
/// </summary>
public enum GrpcWireKind
{
    /// <summary>Client-initiated unary gRPC call carrying a 5-byte length-prefixed Protobuf request.</summary>
    UnaryCall = 1,

    /// <summary>Client-initiated server-streaming gRPC call.</summary>
    ServerStreamCall = 2,

    /// <summary>Host unary reply carrying a 5-byte length-prefixed Protobuf response.</summary>
    UnaryReply = 3,

    /// <summary>Ordered server-streaming message chunk carrying a 5-byte length-prefixed Protobuf item.</summary>
    StreamData = 4,

    /// <summary>Terminal gRPC status/error trailer frame closing a unary or streaming call.</summary>
    Trailers = 5,

    /// <summary>Client cancellation frame aborting an in-flight call or stream.</summary>
    Cancel = 6,

    /// <summary>Mediator notification frame carrying a binary Protobuf payload.</summary>
    Notification = 7,
}
