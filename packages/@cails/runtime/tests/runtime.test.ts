import { describe, expect, test } from "bun:test";
import { readFileSync } from "node:fs";
import { gzipSync } from "node:zlib";
import {
  CAILS_RUNTIME_VERSION,
  CailsError,
  CailsRuntimeClient,
  createMockTransport,
  decodeEnvelope,
  detectPlatformTransport,
  encodeEnvelope,
  isCailsError,
  type CailsHostGlobals,
  type WireEnvelope,
} from "../src/index.ts";

describe("@cails/runtime foundation & protocol", () => {
  test("exports semantic version and discriminates CailsError", () => {
    expect(CAILS_RUNTIME_VERSION).toBe("0.1.0");
    const err = new CailsError({ code: "EMPTY_NAME", msg: "Name is required.", type: "CailsException" });
    expect(isCailsError(err, "EMPTY_NAME")).toBe(true);
    expect(isCailsError(err, "OTHER")).toBe(false);
    expect(() => decodeEnvelope("{}")).toThrow(CailsError);
  });

  test("auto-detects Windows WebView2 transport", () => {
    const sent: unknown[] = [];
    let listener: ((ev: { data: unknown }) => void) | undefined;
    const globals: CailsHostGlobals = {
      chrome: {
        webview: {
          postMessage: (m) => sent.push(m),
          addEventListener: (_t, fn) => { listener = fn; },
        },
      },
    };

    const transport = detectPlatformTransport(globals);
    expect(transport.name).toBe("webview2");
    const received: string[] = [];
    transport.onMessage((j) => received.push(j));
    transport.postMessage('{"v":1,"t":"cancel","id":"1"}');
    listener?.({ data: '{"v":1,"t":"event","name":"ping","data":1}' });

    expect(sent).toEqual(['{"v":1,"t":"cancel","id":"1"}']);
    expect(received).toEqual(['{"v":1,"t":"event","name":"ping","data":1}']);
  });

  test("auto-detects macOS WKWebView and Linux WebKitGTK transport", () => {
    const sent: unknown[] = [];
    const globals: CailsHostGlobals = {
      webkit: {
        messageHandlers: {
          cails: { postMessage: (m) => sent.push(m) },
        },
      },
    };

    const transport = detectPlatformTransport(globals);
    expect(transport.name).toBe("webkit");
    const received: string[] = [];
    transport.onMessage((j) => received.push(j));
    transport.postMessage('{"v":1,"t":"cancel","id":"2"}');
    globals.__cails_receive?.('{"v":1,"t":"event","name":"hello","data":"ok"}');

    expect(sent).toEqual(['{"v":1,"t":"cancel","id":"2"}']);
    expect(received).toEqual(['{"v":1,"t":"event","name":"hello","data":"ok"}']);
  });

  test("call<T> resolves reply, rejects CailsError, and sends cancel on AbortSignal", async () => {
    const mock = createMockTransport();
    const client = new CailsRuntimeClient(mock.adapter);

    const p1 = client.call<{ greeting: string }>("GreetService", "GreetAsync", ["Ada"]);
    const sentCall1 = decodeEnvelope(mock.sentToHost[0]!) as Extract<WireEnvelope, { t: "call" }>;
    mock.emitFromHost(encodeEnvelope({ v: 1, t: "reply", id: sentCall1.id, ok: true, data: { greeting: "Hi Ada" } }));
    expect(await p1).toEqual({ greeting: "Hi Ada" });

    const p2 = client.call("GreetService", "FailAsync", []);
    const sentCall2 = decodeEnvelope(mock.sentToHost[1]!) as Extract<WireEnvelope, { t: "call" }>;
    mock.emitFromHost(encodeEnvelope({
      v: 1, t: "error", id: sentCall2.id, ok: false,
      err: { code: "BAD_INPUT", msg: "Invalid argument" },
    }));
    await expect(p2).rejects.toMatchObject({ code: "BAD_INPUT", message: "Invalid argument" });

    const ac = new AbortController();
    const p3 = client.call("SlowService", "WaitAsync", [], { signal: ac.signal });
    const sentCall3 = decodeEnvelope(mock.sentToHost[2]!) as Extract<WireEnvelope, { t: "call" }>;
    ac.abort();
    await expect(p3).rejects.toMatchObject({ code: "CANCELLED" });
    const cancelFrame = decodeEnvelope(mock.sentToHost[3]!);
    expect(cancelFrame).toEqual({ v: 1, t: "cancel", id: sentCall3.id });
  });

  test("stream<T> iterates ordered chunks and sends cancel on early break", async () => {
    const mock = createMockTransport();
    const client = new CailsRuntimeClient(mock.adapter);

    const iter = client.stream<number>("CounterService", "CountAsync", [3]);
    const sent = decodeEnvelope(mock.sentToHost[0]!) as Extract<WireEnvelope, { t: "call" }>;

    mock.emitFromHost(encodeEnvelope({ v: 1, t: "stream_chunk", id: sent.id, seq: 0, data: 10 }));
    mock.emitFromHost(encodeEnvelope({ v: 1, t: "stream_chunk", id: sent.id, seq: 1, data: 20 }));
    mock.emitFromHost(encodeEnvelope({ v: 1, t: "stream_chunk", id: sent.id, seq: 2, data: 30 }));
    mock.emitFromHost(encodeEnvelope({ v: 1, t: "stream_end", id: sent.id }));

    const items: number[] = [];
    for await (const x of iter) {
      items.push(x);
    }
    expect(items).toEqual([10, 20, 30]);

    const iter2 = client.stream<number>("CounterService", "InfiniteAsync", []);
    const sent2 = decodeEnvelope(mock.sentToHost[1]!) as Extract<WireEnvelope, { t: "call" }>;
    mock.emitFromHost(encodeEnvelope({ v: 1, t: "stream_chunk", id: sent2.id, seq: 0, data: 99 }));
    for await (const x of iter2) {
      expect(x).toBe(99);
      break;
    }
    const cancelFrame = decodeEnvelope(mock.sentToHost[2]!);
    expect(cancelFrame).toEqual({ v: 1, t: "cancel", id: sent2.id });
  });

  test("Events supports on, once, and emit", () => {
    const mock = createMockTransport();
    const client = new CailsRuntimeClient(mock.adapter);
    const seen: number[] = [];
    const onceSeen: number[] = [];

    const off = client.events.on<number>("tick", (n) => seen.push(n));
    client.events.once<number>("tick", (n) => onceSeen.push(n));

    mock.emitFromHost(encodeEnvelope({ v: 1, t: "event", name: "tick", data: 1 }));
    mock.emitFromHost(encodeEnvelope({ v: 1, t: "event", name: "tick", data: 2 }));
    off();
    mock.emitFromHost(encodeEnvelope({ v: 1, t: "event", name: "tick", data: 3 }));

    expect(seen).toEqual([1, 2]);
    expect(onceSeen).toEqual([1]);

    client.events.emit("client:ready", { ok: true });
    expect(decodeEnvelope(mock.sentToHost[0]!)).toEqual({
      v: 1, t: "event", name: "client:ready", data: { ok: true },
    });
  });

  test("minified IIFE bootstrap bundle is <= 6 KB gzipped", () => {
    const raw = readFileSync(new URL("../bundle/cails-runtime.iife.js", import.meta.url));
    const gzipped = gzipSync(raw);
    expect(raw.byteLength).toBeGreaterThan(100);
    expect(gzipped.byteLength).toBeLessThanOrEqual(6144);
  });
});
