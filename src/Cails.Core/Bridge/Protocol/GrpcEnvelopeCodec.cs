using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol.Types;

namespace Cails.Core.Bridge.Protocol;

/// <summary>
/// Pure binary Protobuf codec for <see cref="GrpcEnvelopePayload"/> frames crossing the in-memory WebView bridge.
/// </summary>
public static class GrpcEnvelopeCodec
{
    /// <summary>Transport prefix identifying Cails gRPC Protobuf v1 wire envelopes.</summary>
    public const string TransportPrefix = "gp1:";

    /// <summary>Default maximum decoded envelope byte size (16 MiB).</summary>
    public const int DefaultMaxFrameBytes = 16 * 1024 * 1024;

    /// <summary>Encodes <paramref name="envelope"/> into raw binary Protobuf bytes.</summary>
    public static byte[] EncodeBytes(GrpcEnvelopePayload envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        var w = new ProtoWriter(128);
        if (!string.IsNullOrEmpty(envelope.Id)) { w.WriteStringField(1, envelope.Id); }
        w.WriteUInt32Field(2, (uint)envelope.Kind);
        if (!string.IsNullOrEmpty(envelope.Path)) { w.WriteStringField(3, envelope.Path); }
        if (!envelope.GrpcFrame.IsEmpty) { w.WriteBytesField(4, envelope.GrpcFrame.Span); }
        if (envelope.Seq != 0) { w.WriteInt32Field(5, envelope.Seq); }
        if (envelope.Error is { } err)
        {
            w.WriteUInt32Field(6, (uint)err.Status);
            if (!string.IsNullOrEmpty(err.Message)) { w.WriteStringField(7, err.Message); }
            if (!string.IsNullOrEmpty(err.Code)) { w.WriteStringField(8, err.Code); }
            if (!err.DetailsProto.IsEmpty) { w.WriteBytesField(9, err.DetailsProto.Span); }
            if (!string.IsNullOrEmpty(err.Type)) { w.WriteStringField(11, err.Type); }
            if (!string.IsNullOrEmpty(err.Stack)) { w.WriteStringField(12, err.Stack); }
        }

        if (!string.IsNullOrEmpty(envelope.Scope)) { w.WriteStringField(10, envelope.Scope); }
        return w.ToArray();
    }

    /// <summary>Decodes raw binary Protobuf bytes into a validated <see cref="GrpcEnvelopePayload"/>.</summary>
    public static GrpcEnvelopePayload DecodeBytes(ReadOnlySpan<byte> bytes)
        => DecodeBytesBounded(bytes, DefaultMaxFrameBytes);

    /// <summary>Decodes raw binary Protobuf bytes into a validated <see cref="GrpcEnvelopePayload"/> enforcing <paramref name="maxFrameBytes"/>.</summary>
    public static GrpcEnvelopePayload DecodeBytesBounded(ReadOnlySpan<byte> bytes, int maxFrameBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxFrameBytes);
        if (bytes.IsEmpty)
        {
            throw new FormatException("Empty gRPC bridge envelope.");
        }

        if (bytes.Length > maxFrameBytes)
        {
            throw new FormatException($"gRPC bridge envelope size {bytes.Length} exceeds maximum of {maxFrameBytes} bytes.");
        }

        var id = string.Empty;
        var kind = (GrpcWireKind)0;
        string? path = null;
        ReadOnlyMemory<byte> grpcFrame = default;
        var seq = 0;
        var hasError = false;
        var status = GrpcStatusCode.Ok;
        var errMsg = string.Empty;
        var errCode = string.Empty;
        ReadOnlyMemory<byte> errDetails = default;
        string? errType = null;
        string? errStack = null;
        string? scope = null;

        var reader = new ProtoReader(bytes);
        while (reader.TryReadTag(out var field, out var wireType))
        {
            switch (field)
            {
                case 1: id = reader.ReadString(); break;
                case 2: kind = (GrpcWireKind)reader.ReadVarint32(); break;
                case 3: path = reader.ReadString(); break;
                case 4: grpcFrame = reader.ReadBytes(); break;
                case 5: seq = reader.ReadInt32(); break;
                case 6: status = (GrpcStatusCode)reader.ReadVarint32(); hasError = status != GrpcStatusCode.Ok; break;
                case 7: errMsg = reader.ReadString(); hasError = true; break;
                case 8: errCode = reader.ReadString(); hasError = true; break;
                case 9: errDetails = reader.ReadBytes(); hasError = true; break;
                case 10: scope = reader.ReadString(); break;
                case 11: errType = reader.ReadString(); break;
                case 12: errStack = reader.ReadString(); break;
                default: reader.SkipField(wireType); break;
            }
        }

        ValidateEnvelope(kind, id, path, grpcFrame);
        var error = hasError ? new GrpcErrorPayload(status, errCode, errMsg, errType, errDetails, errStack) : null;
        return new GrpcEnvelopePayload(id, kind, path, grpcFrame, seq, error, scope);
    }

    /// <summary>Serializes <paramref name="envelope"/> into the prefixed binary-Base64 WebView transport frame.</summary>
    public static string Serialize(GrpcEnvelopePayload envelope)
        => TransportPrefix + Convert.ToBase64String(EncodeBytes(envelope));

    /// <summary>Deserializes a prefixed WebView transport frame into a <see cref="GrpcEnvelopePayload"/>.</summary>
    public static GrpcEnvelopePayload Deserialize(string transportFrame)
        => DeserializeBounded(transportFrame, DefaultMaxFrameBytes);

    /// <summary>Deserializes a prefixed WebView transport frame into a <see cref="GrpcEnvelopePayload"/> enforcing <paramref name="maxFrameBytes"/>.</summary>
    public static GrpcEnvelopePayload DeserializeBounded(string transportFrame, int maxFrameBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxFrameBytes);
        if (string.IsNullOrEmpty(transportFrame) || !transportFrame.StartsWith(TransportPrefix, StringComparison.Ordinal))
        {
            throw new FormatException("Missing or invalid gRPC bridge envelope prefix.");
        }

        var payloadSlice = transportFrame.AsSpan(TransportPrefix.Length);
        var maxBase64Chars = (((long)maxFrameBytes + 2L) / 3L * 4L) + 4L;
        if (payloadSlice.Length > maxBase64Chars)
        {
            throw new FormatException($"Transport frame exceeds maximum size of {maxFrameBytes} bytes.");
        }

        var maxBytes = (int)((((long)payloadSlice.Length * 3L) / 4L) + 4L);
        var buffer = new byte[maxBytes];
        if (!Convert.TryFromBase64Chars(payloadSlice, buffer, out var bytesWritten))
        {
            throw new FormatException("Invalid Base64 payload in gRPC bridge envelope.");
        }

        if (bytesWritten > maxFrameBytes)
        {
            throw new FormatException($"Transport frame exceeds maximum size of {maxFrameBytes} bytes.");
        }

        return DecodeBytesBounded(buffer.AsSpan(0, bytesWritten), maxFrameBytes);
    }

    private static void ValidateEnvelope(GrpcWireKind kind, string id, string? path, ReadOnlyMemory<byte> grpcFrame)
    {
        if (kind is < GrpcWireKind.UnaryCall or > GrpcWireKind.Notification)
        {
            throw new FormatException($"Unknown gRPC wire kind {(int)kind}.");
        }

        if (kind != GrpcWireKind.Notification && string.IsNullOrWhiteSpace(id))
        {
            throw new FormatException($"gRPC envelope kind '{kind}' requires a non-empty call id.");
        }

        if (kind is GrpcWireKind.UnaryCall or GrpcWireKind.ServerStreamCall or GrpcWireKind.Notification
            && string.IsNullOrWhiteSpace(path))
        {
            throw new FormatException($"gRPC envelope kind '{kind}' requires a non-empty path/topic.");
        }

        if (!grpcFrame.IsEmpty)
        {
            _ = GrpcFrameCodec.UnpackFrame(grpcFrame);
        }
    }
}
