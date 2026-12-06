namespace Cails.Core.Bridge.Protocol.Types;

/// <summary>
/// Binary multiplexed gRPC-over-bridge envelope transporting 5-byte length-prefixed Protobuf frames
/// and Mediator notifications across the zero-network native WebView bridge.
/// </summary>
public sealed record GrpcEnvelopePayload(
    string Id,
    GrpcWireKind Kind,
    string? Path = null,
    ReadOnlyMemory<byte> GrpcFrame = default,
    int Seq = 0,
    GrpcErrorPayload? Error = null,
    string? Scope = null)
{
    /// <summary>Creates a unary gRPC call envelope wrapping <paramref name="requestProto"/> in a 5-byte gRPC frame.</summary>
    public static GrpcEnvelopePayload CreateUnaryCall(string id, string path, ReadOnlySpan<byte> requestProto)
        => new(id, GrpcWireKind.UnaryCall, Path: path, GrpcFrame: GrpcFrameCodec.PackDataFrame(requestProto));

    /// <summary>Creates a server-streaming gRPC call envelope wrapping <paramref name="requestProto"/> in a 5-byte gRPC frame.</summary>
    public static GrpcEnvelopePayload CreateStreamCall(string id, string path, ReadOnlySpan<byte> requestProto)
        => new(id, GrpcWireKind.ServerStreamCall, Path: path, GrpcFrame: GrpcFrameCodec.PackDataFrame(requestProto));

    /// <summary>Creates a unary gRPC reply envelope wrapping <paramref name="responseProto"/> in a 5-byte gRPC frame.</summary>
    public static GrpcEnvelopePayload CreateUnaryReply(string id, ReadOnlySpan<byte> responseProto)
        => new(id, GrpcWireKind.UnaryReply, GrpcFrame: GrpcFrameCodec.PackDataFrame(responseProto));

    /// <summary>Creates an ordered server-streaming data chunk envelope.</summary>
    public static GrpcEnvelopePayload CreateStreamData(string id, int seq, ReadOnlySpan<byte> itemProto)
        => new(id, GrpcWireKind.StreamData, GrpcFrame: GrpcFrameCodec.PackDataFrame(itemProto), Seq: seq);

    /// <summary>Creates a terminal gRPC trailers envelope with <see cref="GrpcStatusCode.Ok"/> or an error payload.</summary>
    public static GrpcEnvelopePayload CreateTrailers(string id, GrpcErrorPayload? error = null)
        => new(id, GrpcWireKind.Trailers, Error: error);

    /// <summary>Creates a cancellation envelope for an active call or stream.</summary>
    public static GrpcEnvelopePayload CreateCancel(string id)
        => new(id, GrpcWireKind.Cancel);

    /// <summary>Creates a Mediator notification envelope wrapping <paramref name="payloadProto"/> in a 5-byte gRPC frame.</summary>
    public static GrpcEnvelopePayload CreateNotification(string topic, ReadOnlySpan<byte> payloadProto, string? scope = null)
        => new(string.Empty, GrpcWireKind.Notification, Path: topic, GrpcFrame: GrpcFrameCodec.PackDataFrame(payloadProto), Scope: scope);

    /// <summary>Unpacks the embedded 5-byte length-prefixed gRPC data frame to its raw Protobuf message bytes.</summary>
    public ReadOnlyMemory<byte> UnpackMessageBytes()
        => GrpcFrame.IsEmpty ? ReadOnlyMemory<byte>.Empty : GrpcFrameCodec.UnpackFrame(GrpcFrame).Payload;
}
