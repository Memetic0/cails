export interface CailsErrorPayload {
  readonly code: string;
  readonly msg: string;
  readonly type?: string;
  readonly details?: unknown;
}

export interface CallOptions {
  readonly signal?: AbortSignal;
}

export type WireEnvelope =
  | { readonly v: 1; readonly t: "call"; readonly id: string; readonly svc: string; readonly fn: string; readonly args: readonly unknown[] }
  | { readonly v: 1; readonly t: "reply"; readonly id: string; readonly ok: true; readonly data: unknown }
  | { readonly v: 1; readonly t: "error"; readonly id: string; readonly ok: false; readonly err: CailsErrorPayload }
  | { readonly v: 1; readonly t: "cancel"; readonly id: string }
  | { readonly v: 1; readonly t: "stream_chunk"; readonly id: string; readonly seq: number; readonly data: unknown }
  | { readonly v: 1; readonly t: "stream_end"; readonly id: string; readonly err?: CailsErrorPayload }
  | { readonly v: 1; readonly t: "event"; readonly name: string; readonly data: unknown; readonly scope?: string };
