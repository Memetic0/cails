import type { GrpcStatusCode, GrpcWireKind } from "../grpc/grpc-status.ts";

export interface CallOptions {
  readonly signal?: AbortSignal;
}

export interface GrpcErrorPayload {
  readonly status: GrpcStatusCode;
  readonly code: string;
  readonly msg: string;
  readonly type?: string;
  readonly detailsProto?: Uint8Array;
  readonly details?: unknown;
  readonly stack?: string;
}

export interface GrpcEnvelope {
  readonly id: string;
  readonly kind: GrpcWireKind;
  readonly path?: string;
  readonly grpcFrame?: Uint8Array;
  readonly seq?: number;
  readonly error?: GrpcErrorPayload;
  readonly scope?: string;
}
