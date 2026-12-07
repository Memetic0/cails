using System.Buffers.Binary;
using System.Text;
using System.Text.Unicode;
using Cails.Core.Bridge.Protobuf.Types;

namespace Cails.Core.Bridge.Protobuf;

/// <summary>
/// Zero-allocation, NativeAOT-compatible binary Protocol Buffers v3 wire reader over <see cref="ReadOnlySpan{T}"/>.
/// </summary>
public ref struct ProtoReader
{
    /// <summary>Maximum permitted submessage nesting depth.</summary>
    public const int DefaultMaxDepth = 64;

    private readonly ReadOnlySpan<byte> _data;
    private readonly int _depth;
    private int _offset;

    /// <summary>Initializes a new <see cref="ProtoReader"/> over the supplied wire bytes.</summary>
    public ProtoReader(ReadOnlySpan<byte> data) : this(data, 0) { }

    private ProtoReader(ReadOnlySpan<byte> data, int depth) { _data = data; _depth = depth; _offset = 0; }

    /// <summary>Gets a value indicating whether all bytes have been consumed.</summary>
    public readonly bool IsAtEnd => _offset >= _data.Length;

    /// <summary>Attempts to read the next field tag and wire type.</summary>
    public bool TryReadTag(out int fieldNumber, out ProtoWireType wireType)
    {
        if (_offset >= _data.Length)
        {
            fieldNumber = 0;
            wireType = default;
            return false;
        }

        var tag = ReadVarint32();
        fieldNumber = (int)(tag >> 3);
        wireType = (ProtoWireType)(tag & 0x07);
        if (fieldNumber <= 0) { throw new FormatException($"Invalid Protobuf field number {fieldNumber}."); }
        return true;
    }

    /// <summary>Reads an unsigned 32-bit base-128 varint.</summary>
    public uint ReadVarint32() => (uint)ReadVarint64();

    /// <summary>Reads an unsigned 64-bit base-128 varint.</summary>
    public ulong ReadVarint64()
    {
        ulong result = 0;
        var shift = 0;
        while (shift < 64)
        {
            if (_offset >= _data.Length) { throw new FormatException("Truncated Protobuf varint."); }

            var b = _data[_offset++];
            if (shift == 63 && b > 0x01) { throw new FormatException("Malformed 64-bit Protobuf varint."); }
            result |= (ulong)(b & 0x7F) << shift;
            if ((b & 0x80) == 0) { return result; }
            shift += 7;
        }

        throw new FormatException("Malformed Protobuf varint exceeding 10 bytes.");
    }

    /// <summary>Reads a zigzag-encoded signed 32-bit integer (<c>sint32</c>).</summary>
    public int ReadInt32()
    {
        var n = ReadVarint32();
        return (int)((n >> 1) ^ (uint)-(int)(n & 1));
    }

    /// <summary>Reads a zigzag-encoded signed 64-bit integer (<c>sint64</c>).</summary>
    public long ReadInt64()
    {
        var n = ReadVarint64();
        return (long)((n >> 1) ^ (ulong)-(long)(n & 1));
    }

    /// <summary>Reads a boolean varint.</summary>
    public bool ReadBool() => ReadVarint64() != 0;

    /// <summary>Reads an IEEE-754 32-bit little-endian float.</summary>
    public float ReadFloat()
    {
        EnsureRemaining(4);
        var v = BinaryPrimitives.ReadSingleLittleEndian(_data.Slice(_offset, 4));
        _offset += 4;
        return v;
    }

    /// <summary>Reads an IEEE-754 64-bit little-endian double.</summary>
    public double ReadDouble()
    {
        EnsureRemaining(8);
        var v = BinaryPrimitives.ReadDoubleLittleEndian(_data.Slice(_offset, 8));
        _offset += 8;
        return v;
    }

    /// <summary>Reads a length-delimited UTF-8 string.</summary>
    public string ReadString()
    {
        var slice = ReadLengthDelimitedSpan();
        if (slice.IsEmpty) { return string.Empty; }
        if (!Utf8.IsValid(slice)) { throw new FormatException("Invalid UTF-8 sequence in Protobuf string."); }
        return Encoding.UTF8.GetString(slice);
    }

    /// <summary>Reads a length-delimited byte array.</summary>
    public byte[] ReadBytes() => ReadLengthDelimitedSpan().ToArray();

    /// <summary>Reads a length-delimited slice without allocating.</summary>
    public ReadOnlySpan<byte> ReadLengthDelimitedSpan()
    {
        var len = (int)ReadVarint32();
        if (len < 0) { throw new FormatException($"Negative Protobuf length {len}."); }
        EnsureRemaining(len);
        var slice = _data.Slice(_offset, len);
        _offset += len;
        return slice;
    }

    /// <summary>Skips an unrecognized field payload according to its wire type.</summary>
    public void SkipField(ProtoWireType wireType)
    {
        switch (wireType)
        {
            case ProtoWireType.Varint:
                _ = ReadVarint64();
                break;
            case ProtoWireType.Fixed64:
                EnsureRemaining(8);
                _offset += 8;
                break;
            case ProtoWireType.LengthDelimited:
                _ = ReadLengthDelimitedSpan();
                break;
            case ProtoWireType.Fixed32:
                EnsureRemaining(4);
                _offset += 4;
                break;
            default:
                throw new FormatException($"Unsupported Protobuf wire type {(int)wireType}.");
        }
    }

    /// <summary>Reads a nested submessage reader while enforcing <see cref="DefaultMaxDepth"/>.</summary>
    public ProtoReader ReadSubReader()
    {
        if (_depth >= DefaultMaxDepth) { throw new FormatException($"Protobuf nesting depth exceeded maximum of {DefaultMaxDepth}."); }
        return new ProtoReader(ReadLengthDelimitedSpan(), _depth + 1);
    }

    private readonly void EnsureRemaining(int count)
    {
        if ((uint)count > (uint)(_data.Length - _offset))
        {
            throw new FormatException($"Truncated Protobuf payload: needed {count} bytes at offset {_offset} of {_data.Length}.");
        }
    }
}
