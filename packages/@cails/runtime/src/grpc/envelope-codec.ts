import { decodeBytes, encodeBytes } from "../protocol/binary.ts";
import { ProtoReader } from "../protobuf/proto-reader.ts";
import { ProtoWriter } from "../protobuf/proto-writer.ts";
import type { GrpcEnvelope, GrpcErrorPayload } from "../types/wire.ts";
import { GrpcStatusCode, GrpcWireKind } from "./grpc-status.ts";

export const GRPC_TRANSPORT_PREFIX = "gp1:";

export function encodeEnvelopeBytes(env: GrpcEnvelope): Uint8Array {
  const w = new ProtoWriter(64);
  if (env.id.length > 0) { w.writeStringField(1, env.id); }
  w.writeUInt32Field(2, env.kind);
  if (env.path) { w.writeStringField(3, env.path); }
  if (env.grpcFrame && env.grpcFrame.length > 0) { w.writeBytesField(4, env.grpcFrame); }
  if (env.seq) { w.writeInt32Field(5, env.seq); }
  if (env.error) {
    w.writeUInt32Field(6, env.error.status);
    if (env.error.msg) { w.writeStringField(7, env.error.msg); }
    if (env.error.code) { w.writeStringField(8, env.error.code); }
    if (env.error.detailsProto && env.error.detailsProto.length > 0) { w.writeBytesField(9, env.error.detailsProto); }
    if (env.error.type) { w.writeStringField(11, env.error.type); }
    if (env.error.stack) { w.writeStringField(12, env.error.stack); }
  }
  if (env.scope) { w.writeStringField(10, env.scope); }
  return w.finish();
}

export function decodeEnvelopeBytes(bytes: Uint8Array): GrpcEnvelope {
  const r = new ProtoReader(bytes);
  let id = "";
  let kind: GrpcWireKind = 0 as GrpcWireKind;
  let path: string | undefined;
  let grpcFrame: Uint8Array | undefined;
  let seq = 0;
  let hasError = false;
  let status: GrpcStatusCode = GrpcStatusCode.Ok;
  let msg = "";
  let code = "";
  let detailsProto: Uint8Array | undefined;
  let errType: string | undefined;
  let stack: string | undefined;
  let scope: string | undefined;

  let tag = r.nextTag();
  while (tag !== null) {
    const [field, wt] = tag;
    switch (field) {
      case 1: id = r.readString(); break;
      case 2: kind = r.readVarint32() as GrpcWireKind; break;
      case 3: path = r.readString(); break;
      case 4: grpcFrame = r.readBytes(); break;
      case 5: seq = r.readInt32(); break;
      case 6: status = r.readVarint32() as GrpcStatusCode; hasError = status !== GrpcStatusCode.Ok; break;
      case 7: msg = r.readString(); hasError = true; break;
      case 8: code = r.readString(); hasError = true; break;
      case 9: detailsProto = r.readBytes(); hasError = true; break;
      case 10: scope = r.readString(); break;
      case 11: errType = r.readString(); break;
      case 12: stack = r.readString(); break;
      default: r.skipField(wt); break;
    }
    tag = r.nextTag();
  }

  if (kind < GrpcWireKind.UnaryCall || kind > GrpcWireKind.Notification) {
    throw new Error(`Invalid gRPC envelope kind: ${kind}`);
  }

  const error: GrpcErrorPayload | undefined = hasError
    ? { status, code, msg, type: errType, detailsProto, stack }
    : undefined;

  return { id, kind, path, grpcFrame, seq, error, scope };
}

export function encodeEnvelope(env: GrpcEnvelope): string {
  return GRPC_TRANSPORT_PREFIX + encodeBytes(encodeEnvelopeBytes(env));
}

export function decodeEnvelope(frame: string): GrpcEnvelope {
  if (!frame.startsWith(GRPC_TRANSPORT_PREFIX)) {
    throw new Error("Invalid gRPC bridge transport prefix");
  }
  return decodeEnvelopeBytes(decodeBytes(frame.slice(GRPC_TRANSPORT_PREFIX.length)));
}
