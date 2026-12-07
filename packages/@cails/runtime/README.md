# @cails/runtime

In-memory binary gRPC + Protobuf + Mediator bridge runtime for **Cails** desktop applications.

- **Website & Docs**: https://cails.e2e.one
- **Manifest JSON Schema**: https://cails.e2e.one/schemas/cails.v1.json

## Features

- Zero open TCP/UDP ports — communicates over native OS WebView `postMessage` channels (top-frame isolated).
- Authentic 5-byte gRPC framing with Protobuf v3 binary codecs (`ProtoWriter`, `ProtoReader`), strict 64-bit varint overflow checks, and signed/unsigned 64-bit string helpers (`writeInt64Field` / `writeUInt64Field`, `readInt64String` / `readUInt64String`).
- Typed `unary`, `serverStream`, `CailsError`, `Mediator`, and Desktop APIs (`Window`, `Dialog`, `Clipboard`, `Screen`, `Theme`, `onFileDrop`).
