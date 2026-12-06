import type { CailsErrorPayload } from "../types/wire.ts";

export class CailsError extends Error {
  public readonly code: string;
  public readonly remoteType: string | undefined;
  public readonly details: unknown;

  constructor(payload: CailsErrorPayload) {
    super(payload.msg);
    this.name = "CailsError";
    this.code = payload.code;
    this.remoteType = payload.type;
    this.details = payload.details;
  }
}

export function isCailsError(err: unknown, code?: string): err is CailsError {
  if (!(err instanceof CailsError)) {
    return false;
  }
  return code === undefined || err.code === code;
}
