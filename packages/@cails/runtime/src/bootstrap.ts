import { CailsRuntimeClient } from "./client/grpc-client.ts";
import { detectPlatformTransport, type CailsHostGlobals } from "./transport/detect-transport.ts";

interface CailsBootstrapGlobals extends CailsHostGlobals {
  __cails?: CailsRuntimeClient;
}

function isTrustedBootstrapOrigin(g: CailsBootstrapGlobals): boolean {
  if (typeof window === "undefined") { return true; }
  if (window !== window.top) { return false; }
  const rawOrigin = typeof window.location?.origin === "string" ? window.location.origin.toLowerCase() : "";
  const allowed = g.__cails_allowed_origins;
  if (Array.isArray(allowed) && allowed.length > 0) {
    return allowed.some((o) => o.toLowerCase() === rawOrigin);
  }
  if (rawOrigin === "cails://app" || rawOrigin === "https://cails.localhost") { return true; }
  const host = typeof window.location?.hostname === "string" ? window.location.hostname.toLowerCase() : "";
  const proto = typeof window.location?.protocol === "string" ? window.location.protocol.toLowerCase() : "";
  return proto === "http:" && (host === "127.0.0.1" || host === "localhost" || host === "[::1]");
}

const g = globalThis as unknown as CailsBootstrapGlobals;
if (!g.__cails && isTrustedBootstrapOrigin(g)) {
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
        void client.unaryRaw("/__cails.window/StartDrag");
      }
    });
  }
}
