import { CailsRuntimeClient } from "./client/rpc-client.ts";
import { createDesktopApis } from "./desktop/desktop-apis.ts";
import { detectPlatformTransport } from "./transport/detect-transport.ts";
import type { CallOptions } from "./types/wire.ts";

export const CAILS_RUNTIME_VERSION = "0.1.0";

export type { CailsErrorPayload, CallOptions, WireEnvelope } from "./types/wire.ts";
export type { TransportAdapter } from "./types/transport.ts";
export type {
  FileDropPayload,
  FileFilter,
  MessageButtons,
  MessageKind,
  MessageOptions,
  OpenFileOptions,
  SaveFileOptions,
  ScreenDetails,
  SystemThemeName,
  WindowBounds,
} from "./desktop/types.ts";
export { CailsError, isCailsError } from "./errors/cails-error.ts";
export { encodeEnvelope, decodeEnvelope } from "./protocol/envelope-codec.ts";
export { encodeBytes, decodeBytes } from "./protocol/binary.ts";
export { EventBusClient, type EventHandler } from "./events/event-bus.ts";
export { CailsRuntimeClient } from "./client/rpc-client.ts";
export {
  detectPlatformTransport,
  createMockTransport,
  type CailsHostGlobals,
  type MockTransportHandle,
} from "./transport/detect-transport.ts";

let defaultClient: CailsRuntimeClient | undefined;

export function getDefaultClient(): CailsRuntimeClient {
  const g = globalThis as unknown as { __cails?: CailsRuntimeClient };
  if (g.__cails) {
    return g.__cails;
  }
  defaultClient ??= new CailsRuntimeClient(detectPlatformTransport());
  return defaultClient;
}

export function call<T>(svc: string, fn: string, args: readonly unknown[] = [], options?: CallOptions): Promise<T> {
  return getDefaultClient().call<T>(svc, fn, args, options);
}

export function stream<T>(svc: string, fn: string, args: readonly unknown[] = [], options?: CallOptions): AsyncIterable<T> {
  return getDefaultClient().stream<T>(svc, fn, args, options);
}

export const Events = {
  on<T = unknown>(name: string, handler: (data: T) => void): () => void {
    return getDefaultClient().events.on(name, handler);
  },
  once<T = unknown>(name: string, handler: (data: T) => void): () => void {
    return getDefaultClient().events.once(name, handler);
  },
  emit(name: string, data?: unknown, scope?: string): void {
    getDefaultClient().events.emit(name, data, scope);
  },
};

const desktop = createDesktopApis(getDefaultClient);
export const { Window, Dialog, Clipboard, Screen, Theme, onFileDrop } = desktop;
