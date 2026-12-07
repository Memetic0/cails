import { describe, expect, test } from "bun:test";
import { gzipSync } from "node:zlib";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import {
  CAILS_RUNTIME_VERSION,
  CailsError,
  CailsRuntimeClient,
  Clipboard,
  Dialog,
  GrpcStatusCode,
  GrpcWireKind,
  Mediator,
  ProtoReader,
  ProtoWriter,
  Screen,
  Theme,
  Window,
  decodeEnvelope,
  detectPlatformTransport,
  encodeEnvelope,
  isCailsError,
  onFileDrop,
  packGrpcFrame,
  registerErrorDecoder,
  unpackGrpcFrame,
  type CailsHostGlobals,
  type TransportAdapter,
} from "../src/index.ts";

function createLoopbackTransport() {
  const listeners = new Set<(raw: string) => void>();
  const sent: string[] = [];
  const transport: TransportAdapter = {
    name: "loopback",
    postMessage(raw: string) { sent.push(raw); },
    onMessage(handler) {
      listeners.add(handler);
      return () => listeners.delete(handler);
    },
  };
  return {
    transport,
    sent,
    deliverFromHost(raw: string) { for (const fn of listeners) { fn(raw); } },
  };
}

describe("@cails/runtime binary gRPC + Protobuf + Mediator", () => {
  test("exports version, Protobuf writer/reader round-trips all scalar and nested types", () => {
    expect(CAILS_RUNTIME_VERSION).toBe("0.3.0");

    const w = new ProtoWriter()
      .writeBoolField(1, true)
      .writeInt32Field(2, -12345)
      .writeInt64Field(3, "9223372036854775800")
      .writeDoubleField(4, 3.14159)
      .writeStringField(5, "Hello 🌍 こんにちは")
      .writeBytesField(6, new Uint8Array([1, 2, 255]))
      .writeSubMessage(7, (sub) => sub.writeStringField(1, "nested"));

    const packed = packGrpcFrame(w.finish());
    expect(packed[0]).toBe(0x00);
    const unpacked = unpackGrpcFrame(packed);

    const r = new ProtoReader(unpacked);
    let flag = false, neg = 0, big = "", dbl = 0, txt = "", nested = "";
    let raw: Uint8Array = new Uint8Array();
    let tag = r.nextTag();
    while (tag) {
      switch (tag[0]) {
        case 1: flag = r.readBool(); break;
        case 2: neg = r.readInt32(); break;
        case 3: big = r.readInt64String(); break;
        case 4: dbl = r.readDouble(); break;
        case 5: txt = r.readString(); break;
        case 6: raw = r.readBytes(); break;
        case 7: { const sub = r.readSubReader(); sub.nextTag(); nested = sub.readString(); break; }
        default: r.skipField(tag[1]); break;
      }
      tag = r.nextTag();
    }
    expect(flag).toBe(true);
    expect(neg).toBe(-12345);
    expect(big).toBe("9223372036854775800");
    expect(dbl).toBeCloseTo(3.14159, 5);
    expect(txt).toBe("Hello 🌍 こんにちは");
    expect(Array.from(raw)).toEqual([1, 2, 255]);
    expect(nested).toBe("nested");
  });

  test("auto-detects Windows WebView2 and WebKit transports", () => {
    const winSent: string[] = [];
    const winGlobals: CailsHostGlobals = {
      chrome: {
        webview: {
          postMessage: (m) => winSent.push(m),
          addEventListener: () => {},
          removeEventListener: () => {},
        },
      },
    };
    detectPlatformTransport(winGlobals).postMessage("gp1:AA==");
    expect(winSent).toEqual(["gp1:AA=="]);

    const wkSent: string[] = [];
    const wkGlobals: CailsHostGlobals = {
      webkit: { messageHandlers: { cails: { postMessage: (m) => wkSent.push(m) } } },
    };
    detectPlatformTransport(wkGlobals).postMessage("gp1:BB==");
    expect(wkSent).toEqual(["gp1:BB=="]);
  });

  test("unary gRPC resolves binary Protobuf reply, decodes typed CailsError, and cancels on AbortSignal", async () => {
    const loop = createLoopbackTransport();
    const client = new CailsRuntimeClient(loop.transport);
    registerErrorDecoder("CUSTOM_ERR", (r) => { r.nextTag(); return { field: r.readString() }; });

    const reqBytes = new ProtoWriter().writeInt32Field(1, 20).writeInt32Field(2, 22).finish();
    const p1 = client.unary("/Math/Add", reqBytes, (r) => { r.nextTag(); return r.readInt32(); });

    const out1 = decodeEnvelope(loop.sent[0]!);
    expect(out1.kind).toBe(GrpcWireKind.UnaryCall);
    expect(out1.path).toBe("/Math/Add");

    const repBytes = new ProtoWriter().writeInt32Field(1, 42).finish();
    loop.deliverFromHost(encodeEnvelope({ id: out1.id, kind: GrpcWireKind.UnaryReply, grpcFrame: packGrpcFrame(repBytes) }));
    expect(await p1).toBe(42);

    const pErr = client.unary("/Math/Fail", new Uint8Array(), () => 0);
    const outErr = decodeEnvelope(loop.sent[1]!);
    const detailsBytes = new ProtoWriter().writeStringField(1, "email").finish();
    loop.deliverFromHost(encodeEnvelope({
      id: outErr.id,
      kind: GrpcWireKind.Trailers,
      error: { status: GrpcStatusCode.FailedPrecondition, code: "CUSTOM_ERR", msg: "Bad input", detailsProto: detailsBytes },
    }));
    await expect(pErr).rejects.toBeInstanceOf(CailsError);
    try { await pErr; } catch (err) {
      expect(isCailsError(err, "CUSTOM_ERR")).toBe(true);
      expect((err as CailsError<{ field: string }>).grpcStatus).toBe(GrpcStatusCode.FailedPrecondition);
      expect((err as CailsError<{ field: string }>).details).toEqual({ field: "email" });
    }

    const ac = new AbortController();
    const pCancel = client.unary("/Math/Slow", new Uint8Array(), () => 0, { signal: ac.signal });
    const outCancel = decodeEnvelope(loop.sent[2]!);
    ac.abort();
    await expect(pCancel).rejects.toBeInstanceOf(CailsError);
    expect(decodeEnvelope(loop.sent[3]!).kind).toBe(GrpcWireKind.Cancel);
    expect(decodeEnvelope(loop.sent[3]!).id).toBe(outCancel.id);
    client.dispose();
  });

  test("serverStream yields ordered Protobuf chunks and sends Cancel on early break", async () => {
    const loop = createLoopbackTransport();
    const client = new CailsRuntimeClient(loop.transport);

    const items: number[] = [];
    const iterable = client.serverStream("/Stream/Nums", new Uint8Array(), (r) => { r.nextTag(); return r.readInt32(); });
    const out = decodeEnvelope(loop.sent[0]!);
    expect(out.kind).toBe(GrpcWireKind.ServerStreamCall);

    // Deliver out-of-order seq 1 before seq 0 to verify re-ordering
    loop.deliverFromHost(encodeEnvelope({ id: out.id, kind: GrpcWireKind.StreamData, seq: 1, grpcFrame: packGrpcFrame(new ProtoWriter().writeInt32Field(1, 20).finish()) }));
    loop.deliverFromHost(encodeEnvelope({ id: out.id, kind: GrpcWireKind.StreamData, seq: 0, grpcFrame: packGrpcFrame(new ProtoWriter().writeInt32Field(1, 10).finish()) }));

    for await (const val of iterable) {
      items.push(val);
      if (items.length === 2) { break; }
    }
    expect(items).toEqual([10, 20]);
    expect(decodeEnvelope(loop.sent[1]!).kind).toBe(GrpcWireKind.Cancel);
    client.dispose();
  });

  test("Mediator client and Desktop API wrappers exchange binary Protobuf notifications and RPCs", async () => {
    const loop = createLoopbackTransport();
    const client = new CailsRuntimeClient(loop.transport);
    (globalThis as unknown as { __cails?: CailsRuntimeClient }).__cails = client;

    try {
      const clipP = Clipboard.writeText("hello");
      const clipReq = decodeEnvelope(loop.sent[0]!);
      expect(clipReq.path).toBe("/__cails.clipboard/SetText");
      loop.deliverFromHost(encodeEnvelope({ id: clipReq.id, kind: GrpcWireKind.UnaryReply, grpcFrame: packGrpcFrame(new Uint8Array()) }));
      await clipP;

      const screenP = Screen.getPrimary();
      const screenReq = decodeEnvelope(loop.sent[1]!);
      const screenBytes = new ProtoWriter()
        .writeStringField(1, "primary")
        .writeSubMessage(2, (b) => b.writeInt32Field(1, 0).writeInt32Field(2, 0).writeInt32Field(3, 1920).writeInt32Field(4, 1080))
        .writeSubMessage(3, (b) => b.writeInt32Field(1, 0).writeInt32Field(2, 0).writeInt32Field(3, 1920).writeInt32Field(4, 1040))
        .writeDoubleField(4, 2)
        .writeBoolField(5, true)
        .finish();
      loop.deliverFromHost(encodeEnvelope({ id: screenReq.id, kind: GrpcWireKind.UnaryReply, grpcFrame: packGrpcFrame(screenBytes) }));
      const primary = await screenP;
      expect(primary.bounds.width).toBe(1920);
      expect(primary.scaleFactor).toBe(2);

      let seenTheme = "";
      const offTheme = Theme.onChange((t) => { seenTheme = t; });
      loop.deliverFromHost(encodeEnvelope({
        id: "",
        kind: GrpcWireKind.Notification,
        path: "cails:theme-changed",
        grpcFrame: packGrpcFrame(new ProtoWriter().writeStringField(1, "dark").finish()),
      }));
      expect(seenTheme).toBe("dark");
      offTheme();

      let droppedPaths: readonly string[] = [];
      const offDrop = onFileDrop((d) => { droppedPaths = d.paths; });
      loop.deliverFromHost(encodeEnvelope({
        id: "",
        kind: GrpcWireKind.Notification,
        path: "cails:file-drop",
        grpcFrame: packGrpcFrame(new ProtoWriter().writeStringField(1, "/tmp/a.txt").writeDoubleField(2, 10).writeDoubleField(3, 20).finish()),
      }));
      expect(droppedPaths).toEqual(["/tmp/a.txt"]);
      offDrop();

      Mediator.publish("custom:note", "hi", (w, v) => w.writeStringField(1, v), "*");
      const pubEnv = decodeEnvelope(loop.sent[2]!);
      expect(pubEnv.kind).toBe(GrpcWireKind.Notification);
      expect(pubEnv.path).toBe("custom:note");
      expect(pubEnv.scope).toBe("*");

      void Window;
      void Dialog;
    } finally {
      delete (globalThis as unknown as { __cails?: CailsRuntimeClient }).__cails;
      client.dispose();
    }
  });

  test("ProtoReader enforces maximum nesting depth (64) and rejects overflowing varints", () => {
    // Build a 65-deep nested length-delimited message (field 1 wrapping field 1 ...).
    let bytes = new Uint8Array([0x08, 0x01]);
    for (let depth = 0; depth < 66; depth++) {
      bytes = new ProtoWriter().writeBytesField(1, bytes).finish();
    }

    const walk = (reader: ProtoReader): void => {
      const tag = reader.nextTag();
      if (!tag) { return; }
      walk(reader.readSubReader());
    };
    expect(() => walk(new ProtoReader(bytes))).toThrow(/depth/i);

    // 10-byte varint with 10th byte > 1 overflows 64-bit unsigned integer.
    const badVarint = new Uint8Array([0x08, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x02]);
    const r = new ProtoReader(badVarint);
    expect(r.nextTag()).toEqual([1, 0]);
    expect(() => r.readInt64BigInt()).toThrow(/varint/i);
  });

  test("dispose rejects in-flight calls and streams, malformed frames reject cleanly, concurrent stream next preserves order, and invalid flags/UTF-8 throw", async () => {
    // 1. dispose() rejects pending unary calls and terminates active streams without hanging.
    const loop = createLoopbackTransport();
    const client = new CailsRuntimeClient(loop.transport);
    const pendingUnary = client.unary("/Slow/Op", new Uint8Array(), () => 1).catch((err) => err);
    const pendingStream = client.serverStream("/Slow/Stream", new Uint8Array(), () => 1);
    const iter = pendingStream[Symbol.asyncIterator]();
    const pendingNext = iter.next().catch((err) => err);

    client.dispose();
    expect(await pendingUnary).toBeInstanceOf(CailsError);
    expect(await pendingNext).toBeInstanceOf(CailsError);
    await expect(client.unary("/After/Dispose", new Uint8Array(), () => 1)).rejects.toBeInstanceOf(CailsError);

    // 2. Malformed gRPC frame (bad compression flag 0x01) rejects pending unary call instead of hanging.
    const loop2 = createLoopbackTransport();
    const client2 = new CailsRuntimeClient(loop2.transport);
    const badReplyP = client2.unary("/Bad/Frame", new Uint8Array(), () => 1);
    const reqEnv = decodeEnvelope(loop2.sent[0]!);
    const compressedFrame = new Uint8Array([0x01, 0x00, 0x00, 0x00, 0x00]);
    loop2.deliverFromHost(encodeEnvelope({ id: reqEnv.id, kind: GrpcWireKind.UnaryReply, grpcFrame: compressedFrame }));
    await expect(badReplyP).rejects.toBeInstanceOf(CailsError);

    // 3. Concurrent iterator.next() calls receive sequential chunks in strict FIFO order.
    const s = client2.serverStream("/Concurrent/Stream", new Uint8Array(), (r) => { r.nextTag(); return r.readInt32(); });
    const sEnv = decodeEnvelope(loop2.sent[1]!);
    const sIter = s[Symbol.asyncIterator]();
    const pFirst = sIter.next();
    const pSecond = sIter.next();
    loop2.deliverFromHost(encodeEnvelope({ id: sEnv.id, kind: GrpcWireKind.StreamData, seq: 0, grpcFrame: packGrpcFrame(new ProtoWriter().writeInt32Field(1, 101).finish()) }));
    loop2.deliverFromHost(encodeEnvelope({ id: sEnv.id, kind: GrpcWireKind.StreamData, seq: 1, grpcFrame: packGrpcFrame(new ProtoWriter().writeInt32Field(1, 202).finish()) }));
    loop2.deliverFromHost(encodeEnvelope({ id: sEnv.id, kind: GrpcWireKind.Trailers }));
    const [r1, r2, r3] = await Promise.all([pFirst, pSecond, sIter.next()]);
    expect(r1).toEqual({ done: false, value: 101 });
    expect(r2).toEqual({ done: false, value: 202 });
    expect(r3.done).toBe(true);

    // 4. Mediator isolates throwing subscriber so remaining subscribers still receive events.
    let secondCalled = false;
    client2.mediator.subscribe("iso:topic", () => "x", () => { throw new Error("subscriber boom"); });
    client2.mediator.subscribe("iso:topic", () => "x", () => { secondCalled = true; });
    loop2.deliverFromHost(encodeEnvelope({ id: "", kind: GrpcWireKind.Notification, path: "iso:topic", grpcFrame: packGrpcFrame(new Uint8Array()) }));
    expect(secondCalled).toBe(true);
    client2.dispose();

    // 5. unpackGrpcFrame rejects non-zero flag byte and ProtoReader rejects invalid UTF-8 bytes.
    expect(() => unpackGrpcFrame(new Uint8Array([0x01, 0x00, 0x00, 0x00, 0x00]))).toThrow(/flag/i);
    const badUtf8 = new ProtoReader(new Uint8Array([0x0A, 0x02, 0xFF, 0xFE]));
    expect(badUtf8.nextTag()).toEqual([1, 2]);
    expect(() => badUtf8.readString()).toThrow();

    // 6. detectPlatformTransport chains existing __cails_receive without clobbering it.
    const receivedA: string[] = [];
    const receivedB: string[] = [];
    const wkGlobals: CailsHostGlobals = {
      webkit: { messageHandlers: { cails: { postMessage: () => {} } } },
    };
    const tA = detectPlatformTransport(wkGlobals);
    const tB = detectPlatformTransport(wkGlobals);
    tA.onMessage((m) => receivedA.push(m));
    tB.onMessage((m) => receivedB.push(m));
    wkGlobals.__cails_receive?.("gp1:TEST");
    expect(receivedA).toEqual(["gp1:TEST"]);
    expect(receivedB).toEqual(["gp1:TEST"]);
  });

  test("minified IIFE bootstrap bundle is <= 6 KB gzipped", () => {
    const bundlePath = resolve(import.meta.dir, "../bundle/cails-runtime.iife.js");
    const raw = readFileSync(bundlePath);
    const gz = gzipSync(raw, { level: 9 });
    expect(gz.byteLength).toBeLessThanOrEqual(6144);
  });
});
