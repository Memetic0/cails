import { CailsError } from "../errors/cails-error.ts";
import type { WireEnvelope } from "../types/wire.ts";

export function encodeEnvelope(envelope: WireEnvelope): string {
  return JSON.stringify(envelope);
}

export function decodeEnvelope(json: string): WireEnvelope {
  const parsed: unknown = JSON.parse(json);
  if (typeof parsed !== "object" || parsed === null || !("v" in parsed) || !("t" in parsed)) {
    throw new CailsError({ code: "INVALID_FRAME", msg: "Malformed wire protocol envelope." });
  }
  return parsed as WireEnvelope;
}
