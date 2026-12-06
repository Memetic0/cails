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

            async function runConformance() {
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
                // 1. Unary RPC
                report.unarySum = await window.__cails.call("Math", "Add", [20, 22]);

                // 2. Typed CailsError propagation
                try {
                  await window.__cails.call("Math", "Fail", []);
                } catch (err) {
                  report.errorCode = err && err.code ? String(err.code) : "NO_CODE";
                }

                // 3. AbortSignal cancellation
                const ac = new AbortController();
                const slowPromise = window.__cails.call("Math", "Slow", [], { signal: ac.signal });
                setTimeout(() => ac.abort(), 30);
                try {
                  await slowPromise;
                } catch (err) {
                  report.abortCancelled = Boolean(err && (err.name === "AbortError" || err.code === "CANCELLED"));
                }

                // 4. 100-item IAsyncEnumerable stream
                let count = 0;
                let sum = 0;
                for await (const item of window.__cails.stream("Math", "Range", [100])) {
                  count++;
                  sum += Number(item);
                }
                report.streamCount = count;
                report.streamSum = sum;

                // 5. Binary BlobStore fetch (zero base64)
                const blobPath = await window.__cails.call("Blob", "Create", []);
                const resp = await fetch(blobPath);
                const bytes = new Uint8Array(await resp.arrayBuffer());
                report.blobLength = bytes.length;
                let checksum = 0;
                for (let i = 0; i < bytes.length; i++) checksum += bytes[i];
                report.blobChecksum = checksum;

                // 6. Cross-window EventBus ping -> secondary -> pong
                report.crossWindowEcho = await new Promise((resolve, reject) => {
                  const timer = setTimeout(() => reject(new Error("EventBus pong timeout")), 5000);
                  const off = window.__cails.events.on("conformance:pong", (payload) => {
                    clearTimeout(timer);
                    off();
                    resolve(String(payload && payload.echoed ? payload.echoed : ""));
                  });
                  // Wait briefly for secondary window subscription if still loading
                  let tries = 0;
                  const sendPing = () => {
                    window.__cails.events.emit("conformance:ping", { token: "PING_42" }, "secondary");
                    if (++tries < 15) setTimeout(sendPing, 60);
                  };
                  sendPing();
                });

                // 7. Small-payload RPC latency benchmark (30 calls)
                const samples = [];
                for (let i = 0; i < 30; i++) {
                  const t0 = performance.now();
                  await window.__cails.call("Math", "Ping", [i]);
                  samples.push(performance.now() - t0);
                }
                samples.sort((a, b) => a - b);
                report.medianLatencyMs = samples[Math.floor(samples.length / 2)];
              } catch (err) {
                report.failure = String(err && err.stack ? err.stack : err);
              }

              await window.__cails.call("Conformance", "Report", [JSON.stringify(report)]);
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
            window.__cails.events.on("conformance:ping", (payload) => {
              const token = payload && payload.token ? payload.token : "NONE";
              window.__cails.events.emit("conformance:pong", { echoed: "ECHO:" + token }, "main");
            });
            """), "text/javascript; charset=utf-8"),
    });
}
