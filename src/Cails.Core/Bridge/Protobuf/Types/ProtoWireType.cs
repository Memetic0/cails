namespace Cails.Core.Bridge.Protobuf.Types;

/// <summary>
/// Standard Protocol Buffers v3 wire type tags.
/// </summary>
public enum ProtoWireType
{
    /// <summary>Variable-length integer (varint, zigzag sint, bool, enum).</summary>
    Varint = 0,

    /// <summary>64-bit little-endian fixed value (double, fixed64, sfixed64).</summary>
    Fixed64 = 1,

    /// <summary>Length-delimited UTF-8 string, raw bytes, embedded message, or packed repeated field.</summary>
    LengthDelimited = 2,

    /// <summary>32-bit little-endian fixed value (float, fixed32, sfixed32).</summary>
    Fixed32 = 5,
}
