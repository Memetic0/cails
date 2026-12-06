using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using Cails.Core.Bridge.Protobuf.Types;

namespace Cails.Core.Bridge.Protobuf;

/// <summary>
/// Zero-reflection, NativeAOT-compatible binary Protocol Buffers v3 wire writer.
/// </summary>
public sealed class ProtoWriter
{
    private readonly ArrayBufferWriter<byte> _buffer;

    /// <summary>Initializes a new <see cref="ProtoWriter"/> with an optional initial capacity.</summary>
    public ProtoWriter(int initialCapacity = 256) => _buffer = new ArrayBufferWriter<byte>(initialCapacity);

    /// <summary>Gets the written Protobuf bytes as a <see cref="ReadOnlyMemory{T}"/>.</summary>
    public ReadOnlyMemory<byte> WrittenMemory => _buffer.WrittenMemory;

    /// <summary>Gets the written Protobuf bytes as a <see cref="ReadOnlySpan{T}"/>.</summary>
    public ReadOnlySpan<byte> WrittenSpan => _buffer.WrittenSpan;

    /// <summary>Copies the written Protobuf payload into a new byte array.</summary>
    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();

    /// <summary>Writes a field tag combining field number and wire type.</summary>
    public void WriteTag(int fieldNumber, ProtoWireType wireType)
        => WriteVarint32((uint)((fieldNumber << 3) | (int)wireType));

    /// <summary>Writes an unsigned 32-bit base-128 varint.</summary>
    public void WriteVarint32(uint value)
    {
        var span = _buffer.GetSpan(5);
        var i = 0;
        while (value >= 0x80)
        {
            span[i++] = (byte)(value | 0x80);
            value >>= 7;
        }

        span[i++] = (byte)value;
        _buffer.Advance(i);
    }

    /// <summary>Writes an unsigned 64-bit base-128 varint.</summary>
    public void WriteVarint64(ulong value)
    {
        var span = _buffer.GetSpan(10);
        var i = 0;
        while (value >= 0x80)
        {
            span[i++] = (byte)(value | 0x80);
            value >>= 7;
        }

        span[i++] = (byte)value;
        _buffer.Advance(i);
    }

    /// <summary>Writes a zigzag-encoded signed 32-bit integer (<c>sint32</c>).</summary>
    public void WriteInt32(int value) => WriteVarint32((uint)((value << 1) ^ (value >> 31)));

    /// <summary>Writes a zigzag-encoded signed 64-bit integer (<c>sint64</c>).</summary>
    public void WriteInt64(long value) => WriteVarint64((ulong)((value << 1) ^ (value >> 63)));

    /// <summary>Writes a boolean as a single-byte varint.</summary>
    public void WriteBool(bool value) => WriteVarint32(value ? 1u : 0u);

    /// <summary>Writes an IEEE-754 32-bit float in little-endian wire order.</summary>
    public void WriteFloat(float value)
    {
        var span = _buffer.GetSpan(4);
        BinaryPrimitives.WriteSingleLittleEndian(span, value);
        _buffer.Advance(4);
    }

    /// <summary>Writes an IEEE-754 64-bit double in little-endian wire order.</summary>
    public void WriteDouble(double value)
    {
        var span = _buffer.GetSpan(8);
        BinaryPrimitives.WriteDoubleLittleEndian(span, value);
        _buffer.Advance(8);
    }

    /// <summary>Writes a length-delimited UTF-8 string.</summary>
    public void WriteString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0)
        {
            WriteVarint32(0);
            return;
        }

        var byteCount = Encoding.UTF8.GetByteCount(value);
        WriteVarint32((uint)byteCount);
        var span = _buffer.GetSpan(byteCount);
        var written = Encoding.UTF8.GetBytes(value, span);
        _buffer.Advance(written);
    }

    /// <summary>Writes a length-delimited raw byte sequence.</summary>
    public void WriteBytes(ReadOnlySpan<byte> value)
    {
        WriteVarint32((uint)value.Length);
        if (!value.IsEmpty)
        {
            var span = _buffer.GetSpan(value.Length);
            value.CopyTo(span);
            _buffer.Advance(value.Length);
        }
    }

    /// <summary>Writes a tagged zigzag <c>sint32</c> field.</summary>
    public void WriteInt32Field(int tag, int value) { WriteTag(tag, ProtoWireType.Varint); WriteInt32(value); }

    /// <summary>Writes a tagged unsigned <c>uint32</c> field.</summary>
    public void WriteUInt32Field(int tag, uint value) { WriteTag(tag, ProtoWireType.Varint); WriteVarint32(value); }

    /// <summary>Writes a tagged zigzag <c>sint64</c> field.</summary>
    public void WriteInt64Field(int tag, long value) { WriteTag(tag, ProtoWireType.Varint); WriteInt64(value); }

    /// <summary>Writes a tagged unsigned <c>uint64</c> field.</summary>
    public void WriteUInt64Field(int tag, ulong value) { WriteTag(tag, ProtoWireType.Varint); WriteVarint64(value); }

    /// <summary>Writes a tagged boolean field.</summary>
    public void WriteBoolField(int tag, bool value) { WriteTag(tag, ProtoWireType.Varint); WriteBool(value); }

    /// <summary>Writes a tagged 32-bit float field.</summary>
    public void WriteFloatField(int tag, float value) { WriteTag(tag, ProtoWireType.Fixed32); WriteFloat(value); }

    /// <summary>Writes a tagged 64-bit double field.</summary>
    public void WriteDoubleField(int tag, double value) { WriteTag(tag, ProtoWireType.Fixed64); WriteDouble(value); }

    /// <summary>Writes a tagged UTF-8 string field.</summary>
    public void WriteStringField(int tag, string value) { WriteTag(tag, ProtoWireType.LengthDelimited); WriteString(value); }

    /// <summary>Writes a tagged raw bytes or embedded submessage field.</summary>
    public void WriteBytesField(int tag, ReadOnlySpan<byte> value) { WriteTag(tag, ProtoWireType.LengthDelimited); WriteBytes(value); }

    /// <summary>Writes an embedded Protobuf submessage built by <paramref name="encode"/>.</summary>
    public void WriteSubMessage(int tag, Action<ProtoWriter> encode)
    {
        ArgumentNullException.ThrowIfNull(encode);
        var sub = new ProtoWriter(64);
        encode(sub);
        WriteBytesField(tag, sub.WrittenSpan);
    }
}
