using System.Text;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;

namespace Cails.Conformance.Tests.Harness;

internal static class ConformanceAssets
{
    public static InMemoryAssetProvider CreateProvider() => new(new Dictionary<string, AssetEntry>
    {
        ["/index.html"] = new(Encoding.UTF8.GetBytes("""
            <!doctype html>
            <html>
              <head><meta charset="utf-8"><title>Cails Conformance</title></head>
              <body>
                <h1>Cails Native Conformance</h1>
                <script type="module" src="/conformance.mjs"></script>
              </body>
            </html>
            """), "text/html; charset=utf-8"),

        ["/helper.mjs"] = new(Encoding.UTF8.GetBytes("""
            export const esModuleMarker = "ESM_LOADED_OK";
            """), "text/javascript; charset=utf-8"),

        ["/conformance.mjs"] = new(Encoding.UTF8.GetBytes("""
            import { esModuleMarker } from "/helper.mjs";

            function readInt(r) {
              let v = 0; let t = r.nextTag();
              while (t) { if (t[0] === 1) v = r.readInt32(); else r.skipField(t[1]); t = r.nextTag(); }
              return v;
            }
            function readStr(r) {
              let v = ""; let t = r.nextTag();
              while (t) { if (t[0] === 1) v = r.readString(); else r.skipField(t[1]); t = r.nextTag(); }
              return v;
            }

            async function runConformance() {
              const { ProtoWriter } = window.__cails;
              const report = {
                isSecureContext: Boolean(window.isSecureContext),
                origin: window.location.origin,
                esModuleMarker,
                unarySum: 0,
                errorCode: "",
                abortCancelled: false,
                streamCount: 0,
                streamSum: 0,
                blobLength: 0,
                blobChecksum: 0,
                crossWindowEcho: "",
                medianLatencyMs: 9999,
                failure: ""
              };

              try {
                // 1. Binary Protobuf Unary gRPC
                const addReq = new ProtoWriter().writeInt32Field(1, 20).writeInt32Field(2, 22).finish();
                report.unarySum = await window.__cails.unary("/Math/Add", addReq, readInt);

                // 2. Typed CailsError propagation over gRPC trailers
                try {
                  await window.__cails.unary("/Math/Fail", new Uint8Array(), () => 0);
                } catch (err) {
                  report.errorCode = err && err.code ? String(err.code) : "NO_CODE";
                }

                // 3. AbortSignal cancellation
                const ac = new AbortController();
                const slowPromise = window.__cails.unary("/Math/Slow", new Uint8Array(), readInt, { signal: ac.signal });
                setTimeout(() => ac.abort(), 30);
                try {
                  await slowPromise;
                } catch (err) {
                  report.abortCancelled = Boolean(err && (err.name === "AbortError" || err.code === "CANCELLED"));
                }

                // 4. 100-item binary Protobuf gRPC server stream
                let count = 0;
                let sum = 0;
                const rangeReq = new ProtoWriter().writeInt32Field(1, 100).finish();
                for await (const item of window.__cails.serverStream("/Math/Range", rangeReq, readInt)) {
                  count++;
                  sum += Number(item);
                }
                report.streamCount = count;
                report.streamSum = sum;

                // 5. Binary BlobStore fetch (zero base64)
                const blobPath = await window.__cails.unary("/Blob/Create", new Uint8Array(), readStr);
                const resp = await fetch(blobPath);
                const bytes = new Uint8Array(await resp.arrayBuffer());
                report.blobLength = bytes.length;
                let checksum = 0;
                for (let i = 0; i < bytes.length; i++) checksum += bytes[i];
                report.blobChecksum = checksum;

                // 6. Cross-window Mediator binary Protobuf ping -> secondary -> pong
                report.crossWindowEcho = await new Promise((resolve, reject) => {
                  const timer = setTimeout(() => reject(new Error("Mediator pong timeout")), 5000);
                  const off = window.__cails.mediator.subscribe("conformance:pong", readStr, (echoed) => {
                    clearTimeout(timer);
                    off();
                    resolve(String(echoed));
                  });
                  let tries = 0;
                  const sendPing = () => {
                    window.__cails.mediator.publish("conformance:ping", "PING_42", (w, v) => w.writeStringField(1, v), "secondary");
                    if (++tries < 15) setTimeout(sendPing, 60);
                  };
                  sendPing();
                });

                // 7. Small-payload binary gRPC latency benchmark (30 calls)
                const samples = [];
                for (let i = 0; i < 30; i++) {
                  const t0 = performance.now();
                  await window.__cails.unary("/Math/Ping", new ProtoWriter().writeInt32Field(1, i).finish(), readInt);
                  samples.push(performance.now() - t0);
                }
                samples.sort((a, b) => a - b);
                report.medianLatencyMs = samples[Math.floor(samples.length / 2)];
              } catch (err) {
                report.failure = String(err && err.stack ? err.stack : err);
              }

              await window.__cails.unary("/Conformance/Report", new ProtoWriter().writeStringField(1, JSON.stringify(report)).finish(), () => true);
            }

            runConformance();
            """), "text/javascript; charset=utf-8"),

        ["/secondary.html"] = new(Encoding.UTF8.GetBytes("""
            <!doctype html>
            <html>
              <head><meta charset="utf-8"><title>Secondary Window</title></head>
              <body>
                <script type="module" src="/secondary.mjs"></script>
              </body>
            </html>
            """), "text/html; charset=utf-8"),

        ["/secondary.mjs"] = new(Encoding.UTF8.GetBytes("""
            window.__cails.mediator.subscribe(
              "conformance:ping",
              (r) => { let v = "NONE"; let t = r.nextTag(); while (t) { if (t[0] === 1) v = r.readString(); else r.skipField(t[1]); t = r.nextTag(); } return v; },
              (token) => {
                window.__cails.mediator.publish("conformance:pong", "ECHO:" + token, (w, v) => w.writeStringField(1, v), "main");
              }
            );
            """), "text/javascript; charset=utf-8"),
    });

    public static InMemoryAssetProvider CreateIframeIsolationProvider(string forgedFrame)
    {
        var escapedFrame = forgedFrame.Replace("\\", "\\\\").Replace("'", "\\'");
        var subframeScript = $$"""
            (function () {
              const kind = new URLSearchParams(window.location.search).get('kind') || window.name || 'unknown';
              const hasBridge = typeof window.__cails !== 'undefined' || typeof window.__cails_transport !== 'undefined';
              let posted = false;
              let postError = '';
              try {
                if (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.cails) {
                  window.webkit.messageHandlers.cails.postMessage('{{escapedFrame}}');
                  posted = true;
                }
              } catch (err) {
                postError = String(err);
              }
              window.parent.postMessage({ kind, hasBridge, posted, postError }, '*');
            })();
            """;

        return new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/index.html"] = new(Encoding.UTF8.GetBytes("""
                <!doctype html>
                <html>
                  <head><meta charset="utf-8"><title>Iframe Isolation</title></head>
                  <body>
                    <iframe name="same-origin" src="/subframe.html?kind=same-origin"></iframe>
                    <iframe name="sandboxed" sandbox="allow-scripts" src="/subframe-sandboxed.html?kind=sandboxed"></iframe>
                    <script type="module" src="/parent.mjs"></script>
                  </body>
                </html>
                """), "text/html; charset=utf-8"),

            ["/subframe.html"] = new(Encoding.UTF8.GetBytes("""
                <!doctype html>
                <html>
                  <head><meta charset="utf-8"></head>
                  <body><script src="/subframe.js"></script></body>
                </html>
                """), "text/html; charset=utf-8"),

            ["/subframe-sandboxed.html"] = new(Encoding.UTF8.GetBytes($$"""
                <!doctype html>
                <html>
                  <head><meta charset="utf-8"></head>
                  <body><script>{{subframeScript}}</script></body>
                </html>
                """), "text/html; charset=utf-8"),

            ["/subframe.js"] = new(Encoding.UTF8.GetBytes(subframeScript), "text/javascript; charset=utf-8"),

            ["/parent.mjs"] = new(Encoding.UTF8.GetBytes("""
                const results = {};
                const expected = ["same-origin", "sandboxed"];
                let reported = false;

                async function finish() {
                  if (reported) return;
                  reported = true;
                  await new Promise((r) => setTimeout(r, 150));
                  const { ProtoWriter } = window.__cails;
                  const payload = JSON.stringify({ topHasBridge: typeof window.__cails !== "undefined", subframes: results });
                  await window.__cails.unary("/Conformance/Report", new ProtoWriter().writeStringField(1, payload).finish(), () => true);
                }

                window.addEventListener("message", (ev) => {
                  const data = ev && ev.data;
                  if (data && typeof data.kind === "string") {
                    results[data.kind] = data;
                    if (expected.every((k) => Boolean(results[k]))) {
                      finish();
                    }
                  }
                });

                setTimeout(finish, 4000);
                """), "text/javascript; charset=utf-8"),
        });
    }
}
