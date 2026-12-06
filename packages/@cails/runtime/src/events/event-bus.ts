import { encodeEnvelope } from "../protocol/envelope-codec.ts";
import type { TransportAdapter } from "../types/transport.ts";

export type EventHandler<T = unknown> = (data: T) => void;

export class EventBusClient {
  private readonly listeners = new Map<string, Set<EventHandler<unknown>>>();
  private readonly transport: TransportAdapter;

  constructor(transport: TransportAdapter) {
    this.transport = transport;
  }

  public on<T = unknown>(name: string, handler: EventHandler<T>): () => void {
    let set = this.listeners.get(name);
    if (!set) {
      set = new Set();
      this.listeners.set(name, set);
    }
    const wrapped = handler as EventHandler<unknown>;
    set.add(wrapped);
    return () => {
      set?.delete(wrapped);
      if (set && set.size === 0) {
        this.listeners.delete(name);
      }
    };
  }

  public once<T = unknown>(name: string, handler: EventHandler<T>): () => void {
    const unsubscribe = this.on<T>(name, (data) => {
      unsubscribe();
      handler(data);
    });
    return unsubscribe;
  }

  public emit(name: string, data?: unknown, scope?: string): void {
    const frame = scope === undefined
      ? { v: 1 as const, t: "event" as const, name, data: data ?? null }
      : { v: 1 as const, t: "event" as const, name, data: data ?? null, scope };
    this.transport.postMessage(encodeEnvelope(frame));
  }

  public dispatchIncoming(name: string, data: unknown): void {
    const set = this.listeners.get(name);
    if (!set) {
      return;
    }
    for (const handler of Array.from(set)) {
      handler(data);
    }
  }
}
