import { GrpcStatusCode } from "../grpc/grpc-status.ts";
import { ProtoReader } from "../protobuf/proto-reader.ts";
import type { GrpcErrorPayload } from "../types/wire.ts";

const errorDecoders = new Map<string, (reader: ProtoReader) => unknown>();

export function registerErrorDecoder(code: string, decode: (reader: ProtoReader) => unknown): void {
  errorDecoders.set(code, decode);
}

export class CailsError<TDetails = unknown> extends Error {
  public readonly grpcStatus: GrpcStatusCode;
  public readonly code: string;
  public readonly details: TDetails;
  public readonly detailsProto?: Uint8Array;
  public readonly remoteType?: string;
  public readonly remoteStack?: string;

  constructor(payload: GrpcErrorPayload) {
    super(payload.msg);
    this.name = "CailsError";
    this.grpcStatus = payload.status;
    this.code = payload.code;
    this.detailsProto = payload.detailsProto;
    this.remoteType = payload.type;
    this.remoteStack = payload.stack;

    if (payload.details !== undefined) {
      this.details = payload.details as TDetails;
    } else if (payload.detailsProto && payload.detailsProto.length > 0) {
      const decoder = errorDecoders.get(payload.code);
      this.details = (decoder ? decoder(new ProtoReader(payload.detailsProto)) : payload.detailsProto) as TDetails;
    } else {
      this.details = undefined as TDetails;
    }

    Object.setPrototypeOf(this, new.target.prototype);
  }
}

export function isCailsError(value: unknown, code?: string): value is CailsError {
  if (!(value instanceof CailsError)) { return false; }
  return code === undefined || value.code === code;
}
