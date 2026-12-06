import { CailsError } from "../errors/cails-error.ts";
import { decodeEnvelope, encodeEnvelope } from "../grpc/envelope-codec.ts";
import { packGrpcFrame, unpackGrpcFrame } from "../grpc/grpc-frame.ts";
import { GrpcStatusCode, GrpcWireKind } from "../grpc/grpc-status.ts";
import { MediatorClient } from "../mediator/mediator-client.ts";
import { ProtoReader } from "../protobuf/proto-reader.ts";
import { ProtoWriter } from "../protobuf/proto-writer.ts";
import type { TransportAdapter } from "../types/transport.ts";
import type { CallOptions, GrpcEnvelope, GrpcErrorPayload } from "../types/wire.ts";

interface PendingCall {
  resolve(bytes: Uint8Array): void;
  reject(reason: unknown): void;
  cleanup(): void;
}

interface PendingStream {
  push(seq: number, bytes: Uint8Array): void;
  end(err?: GrpcErrorPayload): void;
}

const EMPTY_BYTES = new Uint8Array(0);

export class CailsRuntimeClient {
  private readonly transport: TransportAdapter;
  private readonly pendingCalls = new Map<string, PendingCall>();
  private readonly pendingStreams = new Map<string, PendingStream>();
  private readonly unsubscribeTransport: () => void;
  private nextCallSeq = 0;

  public readonly mediator: MediatorClient;
  public readonly ProtoWriter = ProtoWriter;
  public readonly ProtoReader = ProtoReader;

  constructor(transport: TransportAdapter) {
    this.transport = transport;
    this.mediator = new MediatorClient(transport);
    this.unsubscribeTransport = transport.onMessage((raw) => this.handleIncoming(raw));
  }

  public dispose(): void {
    this.unsubscribeTransport();
  }

  public unaryRaw(path: string, requestBytes: Uint8Array = EMPTY_BYTES, options?: CallOptions): Promise<Uint8Array> {
    if (options?.signal?.aborted) {
      return Promise.reject(new CailsError({ status: GrpcStatusCode.Cancelled, code: "CANCELLED", msg: "The operation was cancelled." }));
    }

    const id = `c:${++this.nextCallSeq}`;
    return new Promise<Uint8Array>((resolve, reject) => {
      const onAbort = () => {
        this.pendingCalls.delete(id);
        this.sendCancel(id);
        reject(new CailsError({ status: GrpcStatusCode.Cancelled, code: "CANCELLED", msg: "The operation was cancelled." }));
      };

      options?.signal?.addEventListener("abort", onAbort, { once: true });
      this.pendingCalls.set(id, {
        resolve,
        reject,
        cleanup: () => options?.signal?.removeEventListener("abort", onAbort),
      });

      this.transport.postMessage(encodeEnvelope({
        id,
        kind: GrpcWireKind.UnaryCall,
        path,
        grpcFrame: packGrpcFrame(requestBytes),
      }));
    });
  }

  public async unary<TRes>(
    path: string,
    requestBytes: Uint8Array,
    decode: (reader: ProtoReader) => TRes,
    options?: CallOptions,
  ): Promise<TRes> {
    const resBytes = await this.unaryRaw(path, requestBytes, options);
    return decode(new ProtoReader(resBytes));
  }

  public serverStreamRaw(path: string, requestBytes: Uint8Array = EMPTY_BYTES, options?: CallOptions): AsyncIterable<Uint8Array> {
    const id = `s:${++this.nextCallSeq}`;
    const buffered = new Map<number, Uint8Array>();
    let expectedSeq = 0;
    let ended = false;
    let terminalError: CailsError | null = null;
    let notifyWaiter: (() => void) | null = null;

    const wake = () => { const cb = notifyWaiter; notifyWaiter = null; cb?.(); };
    const onAbort = () => {
      if (!ended) {
        ended = true;
        terminalError = new CailsError({ status: GrpcStatusCode.Cancelled, code: "CANCELLED", msg: "The stream was cancelled." });
        this.pendingStreams.delete(id);
        this.sendCancel(id);
        wake();
      }
    };

    if (options?.signal?.aborted) {
      ended = true;
      terminalError = new CailsError({ status: GrpcStatusCode.Cancelled, code: "CANCELLED", msg: "The stream was cancelled." });
    } else {
      options?.signal?.addEventListener("abort", onAbort, { once: true });
      this.pendingStreams.set(id, {
        push: (seq, bytes) => { buffered.set(seq, bytes); wake(); },
        end: (err) => {
          ended = true;
          if (err && err.status !== GrpcStatusCode.Ok) { terminalError = new CailsError(err); }
          options?.signal?.removeEventListener("abort", onAbort);
          this.pendingStreams.delete(id);
          wake();
        },
      });

      this.transport.postMessage(encodeEnvelope({
        id,
        kind: GrpcWireKind.ServerStreamCall,
        path,
        grpcFrame: packGrpcFrame(requestBytes),
      }));
    }

    const cancelEarly = () => {
      if (!ended) {
        ended = true;
        options?.signal?.removeEventListener("abort", onAbort);
        this.pendingStreams.delete(id);
        this.sendCancel(id);
        wake();
      }
    };

    return {
      [Symbol.asyncIterator](): AsyncIterator<Uint8Array> {
        return {
          async next(): Promise<IteratorResult<Uint8Array>> {
            while (true) {
              if (buffered.has(expectedSeq)) {
                const value = buffered.get(expectedSeq)!;
                buffered.delete(expectedSeq);
                expectedSeq++;
                return { done: false, value };
              }
              if (ended) {
                if (terminalError) { throw terminalError; }
                return { done: true, value: undefined };
              }
              await new Promise<void>((resolve) => { notifyWaiter = resolve; });
            }
          },
          async return(): Promise<IteratorResult<Uint8Array>> {
            cancelEarly();
            return { done: true, value: undefined };
          },
        };
      },
    };
  }

  public serverStream<TItem>(
    path: string,
    requestBytes: Uint8Array,
    decode: (reader: ProtoReader) => TItem,
    options?: CallOptions,
  ): AsyncIterable<TItem> {
    const rawStream = this.serverStreamRaw(path, requestBytes, options);
    return (async function* (): AsyncIterable<TItem> {
      for await (const chunk of rawStream) {
        yield decode(new ProtoReader(chunk));
      }
    })();
  }

  private sendCancel(id: string): void {
    this.transport.postMessage(encodeEnvelope({ id, kind: GrpcWireKind.Cancel }));
  }

  private handleIncoming(raw: string): void {
    let frame: GrpcEnvelope;
    try { frame = decodeEnvelope(raw); } catch { return; }

    switch (frame.kind) {
      case GrpcWireKind.UnaryReply: {
        const pending = this.pendingCalls.get(frame.id);
        if (pending) {
          this.pendingCalls.delete(frame.id);
          pending.cleanup();
          pending.resolve(frame.grpcFrame ? unpackGrpcFrame(frame.grpcFrame) : EMPTY_BYTES);
        }
        break;
      }
      case GrpcWireKind.StreamData: {
        const bytes = frame.grpcFrame ? unpackGrpcFrame(frame.grpcFrame) : EMPTY_BYTES;
        this.pendingStreams.get(frame.id)?.push(frame.seq ?? 0, bytes);
        break;
      }
      case GrpcWireKind.Trailers: {
        const pendingCall = this.pendingCalls.get(frame.id);
        if (pendingCall) {
          this.pendingCalls.delete(frame.id);
          pendingCall.cleanup();
          if (frame.error && frame.error.status !== GrpcStatusCode.Ok) {
            pendingCall.reject(new CailsError(frame.error));
          } else {
            pendingCall.resolve(EMPTY_BYTES);
          }
          break;
        }
        this.pendingStreams.get(frame.id)?.end(frame.error);
        break;
      }
      case GrpcWireKind.Notification: {
        if (frame.path) {
          const bytes = frame.grpcFrame ? unpackGrpcFrame(frame.grpcFrame) : EMPTY_BYTES;
          this.mediator.dispatchIncoming(frame.path, bytes);
        }
        break;
      }
    }
  }
}
