export const GRPC_HEADER_SIZE = 5;
export const GRPC_DATA_FLAG = 0x00;

export function packGrpcFrame(payload: Uint8Array): Uint8Array {
  const frame = new Uint8Array(GRPC_HEADER_SIZE + payload.length);
  frame[0] = GRPC_DATA_FLAG;
  new DataView(frame.buffer, frame.byteOffset, GRPC_HEADER_SIZE).setUint32(1, payload.length, false);
  frame.set(payload, GRPC_HEADER_SIZE);
  return frame;
}

export function unpackGrpcFrame(frame: Uint8Array): Uint8Array {
  if (frame.length < GRPC_HEADER_SIZE) {
    throw new Error(`Truncated gRPC frame: ${frame.length} bytes`);
  }
  if (frame[0] !== GRPC_DATA_FLAG) {
    throw new Error(`Unsupported gRPC frame flag: 0x${frame[0]!.toString(16)}`);
  }
  const declaredLen = new DataView(frame.buffer, frame.byteOffset, GRPC_HEADER_SIZE).getUint32(1, false);
  if (declaredLen !== frame.length - GRPC_HEADER_SIZE) {
    throw new Error(`Invalid gRPC frame length: header=${declaredLen}, actual=${frame.length - GRPC_HEADER_SIZE}`);
  }
  return frame.subarray(GRPC_HEADER_SIZE);
}
