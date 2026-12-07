# @cails/runtime

In-memory binary gRPC + Protobuf + Mediator bridge runtime for **Cails** desktop applications.

- **Website & Docs**: https://cails.e2e.one
- **Manifest JSON Schema**: https://cails.e2e.one/schemas/cails.v1.json

## Features

- Zero open TCP/UDP ports — communicates over native OS WebView `postMessage` channels.
- Authentic 5-byte gRPC framing with Protobuf v3 binary codecs (`ProtoWriter`, `ProtoReader`).
- Typed `unary`, `serverStream`, `CailsError`, `Mediator`, and Desktop APIs (`Window`, `Dialog`, `Clipboard`, `Screen`, `Theme`, `onFileDrop`).
