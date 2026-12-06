import { CailsRuntimeClient } from "./client/rpc-client.ts";
import { detectPlatformTransport, type CailsHostGlobals } from "./transport/detect-transport.ts";

interface CailsBootstrapGlobals extends CailsHostGlobals {
  __cails?: CailsRuntimeClient;
}

const g = globalThis as unknown as CailsBootstrapGlobals;
if (!g.__cails) {
  const transport = detectPlatformTransport(g);
  const client = new CailsRuntimeClient(transport);
  g.__cails = client;

  if (typeof document !== "undefined" && typeof document.addEventListener === "function") {
    document.addEventListener("mousedown", (e: MouseEvent) => {
      if (e.button !== 0 || !(e.target instanceof Element)) { return; }
      if (e.target.closest("button,input,a,select,textarea,[data-cails-no-drag]")) { return; }
      const el = e.target.closest("[data-cails-drag]") ?? e.target;
      const cssDrag = typeof getComputedStyle === "function" && getComputedStyle(el).getPropertyValue("--cails-draggable").trim() === "drag";
      if (el.hasAttribute("data-cails-drag") || cssDrag) {
        void client.call("__cails.window", "StartDrag", []);
      }
    });
  }
}
