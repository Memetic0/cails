export const CAILS_RUNTIME_VERSION = "0.1.0";

export type { CailsErrorPayload, CallOptions, WireEnvelope } from "./types/wire.ts";
export type { TransportAdapter } from "./types/transport.ts";
export { CailsError, isCailsError } from "./errors/cails-error.ts";
export { encodeEnvelope, decodeEnvelope } from "./protocol/envelope-codec.ts";
