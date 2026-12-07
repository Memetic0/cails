import { WIRE_FIXED32, WIRE_FIXED64, WIRE_LEN, WIRE_VARINT } from "./proto-writer.ts";

const textDecoder = new TextDecoder("utf-8", { fatal: true });

const MAX_PROTO_DEPTH = 64;

export class ProtoReader {
  private readonly buf: Uint8Array;
  private readonly depth: number;
  private offset = 0;

  constructor(buf: Uint8Array, depth = 0) {
    this.buf = buf;
    this.depth = depth;
  }

  public get isAtEnd(): boolean {
    return this.offset >= this.buf.length;
  }

  public nextTag(): [field: number, wireType: number] | null {
    if (this.offset >= this.buf.length) { return null; }
    const tag = this.readVarint32();
    const field = tag >>> 3;
    const wireType = tag & 0x07;
    if (field <= 0) { throw new Error(`Invalid Protobuf field number ${field}`); }
    return [field, wireType];
  }

  public readVarint32(): number {
    let result = 0;
    let shift = 0;
    while (shift < 35) {
      if (this.offset >= this.buf.length) { throw new Error("Truncated Protobuf varint32"); }
      const b = this.buf[this.offset++]!;
      result |= (b & 0x7f) << shift;
      if ((b & 0x80) === 0) { return result >>> 0; }
      shift += 7;
    }
    throw new Error("Malformed Protobuf varint32");
  }

  public readVarint64BigInt(): bigint {
    let result = 0n;
    let shift = 0n;
    while (shift < 64n) {
      if (this.offset >= this.buf.length) { throw new Error("Truncated Protobuf varint64"); }
      const b = BigInt(this.buf[this.offset++]!);
      if (shift === 63n && b > 0x01n) { throw new Error("Malformed Protobuf varint64"); }
      result |= (b & 0x7fn) << shift;
      if ((b & 0x80n) === 0n) { return result; }
      shift += 7n;
    }
    throw new Error("Malformed Protobuf varint64");
  }

  public readInt32(): number {
    const n = this.readVarint32();
    return (n >>> 1) ^ -(n & 1);
  }

  public readInt64BigInt(): bigint {
    const n = this.readVarint64BigInt();
    return (n >> 1n) ^ -(n & 1n);
  }

  public readInt64Number(): number {
    return Number(this.readInt64BigInt());
  }

  public readUInt64Number(): number {
    return Number(this.readVarint64BigInt());
  }

  public readInt64String(): string {
    return this.readInt64BigInt().toString();
  }

  public readUInt64String(): string {
    return this.readVarint64BigInt().toString();
  }

  public readBool(): boolean {
    return this.readVarint64BigInt() !== 0n;
  }

  public readFloat(): number {
    this.ensure(4);
    const v = new DataView(this.buf.buffer, this.buf.byteOffset + this.offset, 4).getFloat32(0, true);
    this.offset += 4;
    return v;
  }

  public readDouble(): number {
    this.ensure(8);
    const v = new DataView(this.buf.buffer, this.buf.byteOffset + this.offset, 8).getFloat64(0, true);
    this.offset += 8;
    return v;
  }

  public readBytes(): Uint8Array {
    const len = this.readVarint32();
    this.ensure(len);
    const slice = this.buf.slice(this.offset, this.offset + len);
    this.offset += len;
    return slice;
  }

  public readString(): string {
    const len = this.readVarint32();
    if (len === 0) { return ""; }
    this.ensure(len);
    const str = textDecoder.decode(this.buf.subarray(this.offset, this.offset + len));
    this.offset += len;
    return str;
  }

  public readSubReader(): ProtoReader {
    if (this.depth >= MAX_PROTO_DEPTH) {
      throw new Error(`Protobuf nesting depth exceeded maximum of ${MAX_PROTO_DEPTH}`);
    }
    const len = this.readVarint32();
    this.ensure(len);
    const sub = this.buf.subarray(this.offset, this.offset + len);
    this.offset += len;
    return new ProtoReader(sub, this.depth + 1);
  }

  public skipField(wireType: number): void {
    switch (wireType) {
      case WIRE_VARINT: this.readVarint64BigInt(); break;
      case WIRE_FIXED64: this.ensure(8); this.offset += 8; break;
      case WIRE_LEN: { const len = this.readVarint32(); this.ensure(len); this.offset += len; break; }
      case WIRE_FIXED32: this.ensure(4); this.offset += 4; break;
      default: throw new Error(`Unsupported Protobuf wire type ${wireType}`);
    }
  }

  private ensure(count: number): void {
    if (count < 0 || count > this.buf.length - this.offset) {
      throw new Error(`Truncated Protobuf payload: needed ${count} bytes at ${this.offset}/${this.buf.length}`);
    }
  }
}
