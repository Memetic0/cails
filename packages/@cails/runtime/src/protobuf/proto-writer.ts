const textEncoder = new TextEncoder();

export const WIRE_VARINT = 0;
export const WIRE_FIXED64 = 1;
export const WIRE_LEN = 2;
export const WIRE_FIXED32 = 5;

export class ProtoWriter {
  private buf: Uint8Array;
  private len = 0;

  constructor(initialCapacity = 64) {
    this.buf = new Uint8Array(initialCapacity);
  }

  private ensure(extra: number): void {
    const needed = this.len + extra;
    if (needed <= this.buf.length) { return; }
    let nextCap = this.buf.length * 2;
    while (nextCap < needed) { nextCap *= 2; }
    const next = new Uint8Array(nextCap);
    next.set(this.buf.subarray(0, this.len));
    this.buf = next;
  }

  public writeTag(field: number, wireType: number): this {
    return this.writeVarint32(((field << 3) | wireType) >>> 0);
  }

  public writeVarint32(value: number): this {
    let v = value >>> 0;
    this.ensure(5);
    while (v >= 0x80) {
      this.buf[this.len++] = (v & 0x7f) | 0x80;
      v >>>= 7;
    }
    this.buf[this.len++] = v;
    return this;
  }

  public writeVarint64(value: bigint | number): this {
    let v = typeof value === "bigint" ? BigInt.asUintN(64, value) : BigInt.asUintN(64, BigInt(Math.trunc(value)));
    this.ensure(10);
    while (v >= 0x80n) {
      this.buf[this.len++] = Number((v & 0x7fn) | 0x80n);
      v >>= 7n;
    }
    this.buf[this.len++] = Number(v);
    return this;
  }

  public writeInt32(value: number): this {
    const n = value | 0;
    return this.writeVarint32(((n << 1) ^ (n >> 31)) >>> 0);
  }

  public writeInt64(value: bigint | number | string): this {
    const s = typeof value === "bigint" ? value : typeof value === "string" ? BigInt(value) : BigInt(Math.trunc(value));
    const zz = (s << 1n) ^ (s >> 63n);
    return this.writeVarint64(BigInt.asUintN(64, zz));
  }

  public writeBool(value: boolean): this {
    return this.writeVarint32(value ? 1 : 0);
  }

  public writeFloat(value: number): this {
    this.ensure(4);
    new DataView(this.buf.buffer, this.buf.byteOffset + this.len, 4).setFloat32(0, value, true);
    this.len += 4;
    return this;
  }

  public writeDouble(value: number): this {
    this.ensure(8);
    new DataView(this.buf.buffer, this.buf.byteOffset + this.len, 8).setFloat64(0, value, true);
    this.len += 8;
    return this;
  }

  public writeString(value: string): this {
    if (value.length === 0) { return this.writeVarint32(0); }
    const bytes = textEncoder.encode(value);
    return this.writeBytes(bytes);
  }

  public writeBytes(bytes: Uint8Array): this {
    this.writeVarint32(bytes.length);
    if (bytes.length > 0) {
      this.ensure(bytes.length);
      this.buf.set(bytes, this.len);
      this.len += bytes.length;
    }
    return this;
  }

  public writeInt32Field(tag: number, value: number): this { return this.writeTag(tag, WIRE_VARINT).writeInt32(value); }
  public writeUInt32Field(tag: number, value: number): this { return this.writeTag(tag, WIRE_VARINT).writeVarint32(value); }
  public writeInt64Field(tag: number, value: bigint | number | string): this { return this.writeTag(tag, WIRE_VARINT).writeInt64(value); }
  public writeUInt64Field(tag: number, value: bigint | number | string): this { return this.writeTag(tag, WIRE_VARINT).writeVarint64(typeof value === "string" ? BigInt(value) : value); }
  public writeBoolField(tag: number, value: boolean): this { return this.writeTag(tag, WIRE_VARINT).writeBool(value); }
  public writeFloatField(tag: number, value: number): this { return this.writeTag(tag, WIRE_FIXED32).writeFloat(value); }
  public writeDoubleField(tag: number, value: number): this { return this.writeTag(tag, WIRE_FIXED64).writeDouble(value); }
  public writeStringField(tag: number, value: string): this { return this.writeTag(tag, WIRE_LEN).writeString(value); }
  public writeBytesField(tag: number, bytes: Uint8Array): this { return this.writeTag(tag, WIRE_LEN).writeBytes(bytes); }

  public writeSubMessage(tag: number, encode: (sub: ProtoWriter) => void): this {
    const sub = new ProtoWriter(32);
    encode(sub);
    return this.writeBytesField(tag, sub.finish());
  }

  public finish(): Uint8Array {
    return this.buf.slice(0, this.len);
  }
}
