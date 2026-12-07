using System.Buffers.Binary;

namespace Cails.Core.Bridge.Protocol;

/// <summary>
/// Implements standard 5-byte gRPC length-prefixed framing:
/// <c>[1-byte flags (0x00=data, 0x80=trailers)][4-byte big-endian uint32 length][protobuf payload]</c>.
/// </summary>
public static class GrpcFrameCodec
{
    /// <summary>Header size in bytes for every gRPC length-prefixed frame.</summary>
    public const int HeaderSize = 5;

    /// <summary>Uncompressed gRPC message frame flag.</summary>
    public const byte DataFlag = 0x00;

    /// <summary>gRPC-Web trailers frame flag.</summary>
    public const byte TrailerFlag = 0x80;

    /// <summary>Packs a raw Protobuf message into a 5-byte length-prefixed gRPC data frame.</summary>
    public static byte[] PackDataFrame(ReadOnlySpan<byte> protobufMessage)
    {
        var frame = new byte[HeaderSize + protobufMessage.Length];
        frame[0] = DataFlag;
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(1, 4), (uint)protobufMessage.Length);
        protobufMessage.CopyTo(frame.AsSpan(HeaderSize));
        return frame;
    }

    /// <summary>Unpacks and validates a 5-byte length-prefixed gRPC frame.</summary>
    public static (byte Flags, ReadOnlyMemory<byte> Payload) UnpackFrame(ReadOnlyMemory<byte> grpcFrame)
    {
        if (grpcFrame.Length < HeaderSize)
        {
            throw new FormatException($"Truncated gRPC frame: expected at least {HeaderSize} bytes, got {grpcFrame.Length}.");
        }

        var span = grpcFrame.Span;
        var flags = span[0];
        if (flags != DataFlag)
        {
            throw new FormatException($"Unsupported gRPC frame flag 0x{flags:X2}; compressed frames are not supported.");
        }

        var declaredLen = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(1, 4));
        if (declaredLen != (uint)(grpcFrame.Length - HeaderSize))
        {
            throw new FormatException(
                $"Invalid gRPC frame length: header declared {declaredLen} bytes, actual payload is {grpcFrame.Length - HeaderSize} bytes.");
        }

        return (flags, grpcFrame.Slice(HeaderSize, (int)declaredLen));
    }
}
