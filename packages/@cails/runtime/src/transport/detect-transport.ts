import type { TransportAdapter } from "../types/transport.ts";

interface WebView2MessageEvent {
  readonly data: unknown;
}

interface WebView2Channel {
  postMessage(message: unknown): void;
  addEventListener(type: "message", listener: (ev: WebView2MessageEvent) => void): void;
  removeEventListener?(type: "message", listener: (ev: WebView2MessageEvent) => void): void;
}

interface WebKitMessageHandler {
  postMessage(message: unknown): void;
}

export interface CailsHostGlobals {
  __cails_transport?: TransportAdapter;
  __cails_receive?: (json: string) => void;
  __cails_allowed_origins?: readonly string[];
  chrome?: { readonly webview?: WebView2Channel };
  webkit?: { readonly messageHandlers?: { readonly cails?: WebKitMessageHandler } };
}

export interface MockTransportHandle {
  readonly adapter: TransportAdapter;
  readonly sentToHost: string[];
  emitFromHost(json: string): void;
}

export function createMockTransport(name = "mock"): MockTransportHandle {
  const listeners = new Set<(json: string) => void>();
  const sentToHost: string[] = [];

  return {
    sentToHost,
    emitFromHost(json: string) {
      for (const listener of listeners) {
        listener(json);
      }
    },
    adapter: {
      name,
      postMessage(json: string) {
        sentToHost.push(json);
      },
      onMessage(listener: (json: string) => void) {
        listeners.add(listener);
        return () => {
          listeners.delete(listener);
        };
      },
    },
  };
}

export function detectPlatformTransport(hostGlobals: CailsHostGlobals = globalThis as unknown as CailsHostGlobals): TransportAdapter {
  if (hostGlobals.__cails_transport) {
    return hostGlobals.__cails_transport;
  }

  const webview2 = hostGlobals.chrome?.webview;
  if (webview2 && typeof webview2.postMessage === "function") {
    return {
      name: "webview2",
      postMessage(json: string) {
        webview2.postMessage(json);
      },
      onMessage(listener: (json: string) => void) {
        const handler = (ev: WebView2MessageEvent) => {
          const payload = typeof ev.data === "string" ? ev.data : JSON.stringify(ev.data);
          listener(payload);
        };
        webview2.addEventListener("message", handler);
        return () => {
          webview2.removeEventListener?.("message", handler);
        };
      },
    };
  }

  const webkitHandler = hostGlobals.webkit?.messageHandlers?.cails;
  if (webkitHandler && typeof webkitHandler.postMessage === "function") {
    const listeners = new Set<(json: string) => void>();
    const prevReceive = typeof hostGlobals.__cails_receive === "function" ? hostGlobals.__cails_receive : null;
    hostGlobals.__cails_receive = (json: string) => {
      if (prevReceive) {
        try { prevReceive(json); } catch { /* isolate previous hook */ }
      }
      for (const listener of Array.from(listeners)) {
        try { listener(json); } catch { /* isolate listener */ }
      }
    };

    return {
      name: "webkit",
      postMessage(json: string) {
        webkitHandler.postMessage(json);
      },
      onMessage(listener: (json: string) => void) {
        listeners.add(listener);
        return () => {
          listeners.delete(listener);
        };
      },
    };
  }

  return createMockTransport("noop").adapter;
}
