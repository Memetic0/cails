import { encodeEnvelope } from "../grpc/envelope-codec.ts";
import { packGrpcFrame } from "../grpc/grpc-frame.ts";
import { GrpcWireKind } from "../grpc/grpc-status.ts";
import { ProtoReader } from "../protobuf/proto-reader.ts";
import { ProtoWriter } from "../protobuf/proto-writer.ts";
import type { TransportAdapter } from "../types/transport.ts";

type BytesListener = (bytes: Uint8Array) => void;

export class MediatorClient {
  private readonly transport: TransportAdapter;
  private readonly listeners = new Map<string, Set<BytesListener>>();

  constructor(transport: TransportAdapter) {
    this.transport = transport;
  }

  public subscribeBytes(topic: string, handler: BytesListener): () => void {
    let bucket = this.listeners.get(topic);
    if (!bucket) {
      bucket = new Set();
      this.listeners.set(topic, bucket);
    }
    bucket.add(handler);
    return () => {
      bucket?.delete(handler);
      if (bucket && bucket.size === 0) {
        this.listeners.delete(topic);
      }
    };
  }

  public subscribe<T>(topic: string, decode: (reader: ProtoReader) => T, handler: (payload: T) => void): () => void {
    return this.subscribeBytes(topic, (bytes) => handler(decode(new ProtoReader(bytes))));
  }

  public once<T>(topic: string, decode: (reader: ProtoReader) => T, handler: (payload: T) => void): () => void {
    const off = this.subscribe(topic, decode, (payload) => {
      off();
      handler(payload);
    });
    return off;
  }

  public publishBytes(topic: string, payloadBytes: Uint8Array, scope?: string): void {
    this.transport.postMessage(encodeEnvelope({
      id: "",
      kind: GrpcWireKind.Notification,
      path: topic,
      grpcFrame: packGrpcFrame(payloadBytes),
      scope,
    }));
  }

  public publish<T>(topic: string, payload: T, encode: (writer: ProtoWriter, value: T) => void, scope?: string): void {
    const writer = new ProtoWriter(64);
    encode(writer, payload);
    this.publishBytes(topic, writer.finish(), scope);
  }

  public dispatchIncoming(topic: string, payloadBytes: Uint8Array): void {
    const bucket = this.listeners.get(topic);
    if (!bucket) { return; }
    for (const listener of Array.from(bucket)) {
      try {
        listener(payloadBytes);
      } catch {
        // Isolate subscriber faults so remaining listeners still receive the notification.
      }
    }
  }
}
