import { CailsError } from "../errors/cails-error.ts";
import { EventBusClient } from "../events/event-bus.ts";
import { decodeEnvelope, encodeEnvelope } from "../protocol/envelope-codec.ts";
import type { TransportAdapter } from "../types/transport.ts";
import type { CallOptions, CailsErrorPayload, WireEnvelope } from "../types/wire.ts";

interface PendingCall {
  resolve(value: unknown): void;
  reject(reason: unknown): void;
  cleanup(): void;
}

interface PendingStream {
  push(seq: number, item: unknown): void;
  end(err?: CailsErrorPayload): void;
}

export class CailsRuntimeClient {
  private readonly transport: TransportAdapter;
  private readonly pendingCalls = new Map<string, PendingCall>();
  private readonly pendingStreams = new Map<string, PendingStream>();
  private readonly unsubscribeTransport: () => void;
  private nextCallSeq = 0;

  public readonly events: EventBusClient;

  constructor(transport: TransportAdapter) {
    this.transport = transport;
    this.events = new EventBusClient(transport);
    this.unsubscribeTransport = transport.onMessage((json) => this.handleIncoming(json));
  }

  public dispose(): void {
    this.unsubscribeTransport();
  }

  public call<T>(svc: string, fn: string, args: readonly unknown[] = [], options?: CallOptions): Promise<T> {
    if (options?.signal?.aborted) {
      return Promise.reject(new CailsError({ code: "CANCELLED", msg: "The operation was cancelled." }));
    }

    const id = `c:${++this.nextCallSeq}`;

    return new Promise<T>((resolve, reject) => {
      const onAbort = () => {
        this.pendingCalls.delete(id);
        this.sendCancel(id);
        reject(new CailsError({ code: "CANCELLED", msg: "The operation was cancelled." }));
      };

      options?.signal?.addEventListener("abort", onAbort, { once: true });

      this.pendingCalls.set(id, {
        resolve: (value) => resolve(value as T),
        reject,
        cleanup: () => options?.signal?.removeEventListener("abort", onAbort),
      });

      this.transport.postMessage(encodeEnvelope({ v: 1, t: "call", id, svc, fn, args }));
    });
  }

  public stream<T>(svc: string, fn: string, args: readonly unknown[] = [], options?: CallOptions): AsyncIterable<T> {
    const id = `s:${++this.nextCallSeq}`;
    const buffered = new Map<number, T>();
    let expectedSeq = 0;
    let ended = false;
    let terminalError: CailsError | null = null;
    let notifyWaiter: (() => void) | null = null;

    const wake = () => {
      const cb = notifyWaiter;
      notifyWaiter = null;
      cb?.();
    };

    const onAbort = () => {
      if (!ended) {
        ended = true;
        terminalError = new CailsError({ code: "CANCELLED", msg: "The stream was cancelled." });
        this.pendingStreams.delete(id);
        this.sendCancel(id);
        wake();
      }
    };

    if (options?.signal?.aborted) {
      ended = true;
      terminalError = new CailsError({ code: "CANCELLED", msg: "The stream was cancelled." });
    } else {
      options?.signal?.addEventListener("abort", onAbort, { once: true });
      this.pendingStreams.set(id, {
        push: (seq, item) => {
          buffered.set(seq, item as T);
          wake();
        },
        end: (err) => {
          ended = true;
          if (err) {
            terminalError = new CailsError(err);
          }
          options?.signal?.removeEventListener("abort", onAbort);
          this.pendingStreams.delete(id);
          wake();
        },
      });
      this.transport.postMessage(encodeEnvelope({ v: 1, t: "call", id, svc, fn, args }));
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
      [Symbol.asyncIterator](): AsyncIterator<T> {
        return {
          async next(): Promise<IteratorResult<T>> {
            while (true) {
              if (buffered.has(expectedSeq)) {
                const value = buffered.get(expectedSeq) as T;
                buffered.delete(expectedSeq);
                expectedSeq++;
                return { done: false, value };
              }
              if (ended) {
                if (terminalError) {
                  throw terminalError;
                }
                return { done: true, value: undefined };
              }
              await new Promise<void>((resolve) => {
                notifyWaiter = resolve;
              });
            }
          },
          async return(): Promise<IteratorResult<T>> {
            cancelEarly();
            return { done: true, value: undefined };
          },
        };
      },
    };
  }

  private sendCancel(id: string): void {
    this.transport.postMessage(encodeEnvelope({ v: 1, t: "cancel", id }));
  }

  private handleIncoming(json: string): void {
    let frame: WireEnvelope;
    try {
      frame = decodeEnvelope(json);
    } catch {
      return;
    }

    switch (frame.t) {
      case "reply": {
        const pending = this.pendingCalls.get(frame.id);
        if (pending) {
          this.pendingCalls.delete(frame.id);
          pending.cleanup();
          pending.resolve(frame.data);
        }
        break;
      }
      case "error": {
        const pending = this.pendingCalls.get(frame.id);
        if (pending) {
          this.pendingCalls.delete(frame.id);
          pending.cleanup();
          pending.reject(new CailsError(frame.err));
        }
        break;
      }
      case "stream_chunk": {
        this.pendingStreams.get(frame.id)?.push(frame.seq, frame.data);
        break;
      }
      case "stream_end": {
        this.pendingStreams.get(frame.id)?.end(frame.err);
        break;
      }
      case "event": {
        this.events.dispatchIncoming(frame.name, frame.data);
        break;
      }
    }
  }
}
