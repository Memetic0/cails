import { CailsRuntimeClient } from "./client/rpc-client.ts";
import { detectPlatformTransport, type CailsHostGlobals } from "./transport/detect-transport.ts";

interface CailsBootstrapGlobals extends CailsHostGlobals {
  __cails?: CailsRuntimeClient;
}

const g = globalThis as unknown as CailsBootstrapGlobals;
if (!g.__cails) {
  const transport = detectPlatformTransport(g);
  g.__cails = new CailsRuntimeClient(transport);
}
