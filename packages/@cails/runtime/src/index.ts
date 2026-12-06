import { CailsRuntimeClient } from "./client/grpc-client.ts";
import { createDesktopApis } from "./desktop/desktop-apis.ts";
import { ProtoReader } from "./protobuf/proto-reader.ts";
import { ProtoWriter } from "./protobuf/proto-writer.ts";
import { detectPlatformTransport, type CailsHostGlobals } from "./transport/detect-transport.ts";
import type { CallOptions } from "./types/wire.ts";

export const CAILS_RUNTIME_VERSION = "0.2.0";

export { CailsRuntimeClient } from "./client/grpc-client.ts";
export { CailsError, isCailsError, registerErrorDecoder } from "./errors/cails-error.ts";
export { decodeEnvelope, decodeEnvelopeBytes, encodeEnvelope, encodeEnvelopeBytes, GRPC_TRANSPORT_PREFIX } from "./grpc/envelope-codec.ts";
export { GRPC_DATA_FLAG, GRPC_HEADER_SIZE, packGrpcFrame, unpackGrpcFrame } from "./grpc/grpc-frame.ts";
export { GrpcStatusCode, GrpcWireKind } from "./grpc/grpc-status.ts";
export { MediatorClient } from "./mediator/mediator-client.ts";
export { decodeBytes, encodeBytes } from "./protocol/binary.ts";
export { ProtoReader } from "./protobuf/proto-reader.ts";
export { ProtoWriter, WIRE_FIXED32, WIRE_FIXED64, WIRE_LEN, WIRE_VARINT } from "./protobuf/proto-writer.ts";
export { detectPlatformTransport, type CailsHostGlobals } from "./transport/detect-transport.ts";
export type { TransportAdapter } from "./types/transport.ts";
export type { CallOptions, GrpcEnvelope, GrpcErrorPayload } from "./types/wire.ts";
export type {
  FileFilter,
  FileDropPayload,
  MessageOptions,
  OpenFileOptions,
  SaveFileOptions,
  ScreenDetails,
  SystemThemeName,
  WindowBounds,
} from "./desktop/types.ts";

let defaultClient: CailsRuntimeClient | null = null;

export function getRuntimeClient(): CailsRuntimeClient {
  const g = globalThis as unknown as CailsHostGlobals & { __cails?: CailsRuntimeClient };
  if (g.__cails) { return g.__cails; }
  if (!defaultClient) { defaultClient = new CailsRuntimeClient(detectPlatformTransport(g)); }
  return defaultClient;
}

export function unary<TRes>(
  path: string,
  requestBytes: Uint8Array,
  decode: (reader: ProtoReader) => TRes,
  options?: CallOptions,
): Promise<TRes> {
  return getRuntimeClient().unary<TRes>(path, requestBytes, decode, options);
}

export function serverStream<TItem>(
  path: string,
  requestBytes: Uint8Array,
  decode: (reader: ProtoReader) => TItem,
  options?: CallOptions,
): AsyncIterable<TItem> {
  return getRuntimeClient().serverStream<TItem>(path, requestBytes, decode, options);
}

export const Mediator = {
  subscribe: <T>(topic: string, decode: (reader: ProtoReader) => T, handler: (payload: T) => void): (() => void) =>
    getRuntimeClient().mediator.subscribe(topic, decode, handler),
  once: <T>(topic: string, decode: (reader: ProtoReader) => T, handler: (payload: T) => void): (() => void) =>
    getRuntimeClient().mediator.once(topic, decode, handler),
  publish: <T>(topic: string, payload: T, encode: (writer: ProtoWriter, value: T) => void, scope?: string): void =>
    getRuntimeClient().mediator.publish(topic, payload, encode, scope),
  subscribeBytes: (topic: string, handler: (bytes: Uint8Array) => void): (() => void) =>
    getRuntimeClient().mediator.subscribeBytes(topic, handler),
  publishBytes: (topic: string, payloadBytes: Uint8Array, scope?: string): void =>
    getRuntimeClient().mediator.publishBytes(topic, payloadBytes, scope),
};

export const { Window, Dialog, Clipboard, Screen, Theme, onFileDrop } = createDesktopApis(getRuntimeClient);
