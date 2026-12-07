# Cails

**Cails** is a native C# / .NET 10 desktop application framework inspired by Wails — combining OS-native WebViews (WebView2, WKWebView, WebKit2GTK 4.1), a zero-network binary gRPC + Protobuf in-memory bridge, a first-party NativeAOT Mediator, compile-time Roslyn binding generation, and single-binary NativeAOT packaging.

- **Website & Docs**: https://cails.e2e.one
- **Manifest JSON Schema**: https://cails.e2e.one/schemas/cails.v1.json

## Quick Start

```bash
dotnet tool install -g Cails.Cli
cails doctor
cails init MyDesktopApp -t react-ts --pm pnpm
cd MyDesktopApp
cails dev
```

Supported frontend templates: `react-ts`, `vue-ts`, `angular-ts` (Angular v22), `svelte-ts`, `solid-ts`, and `vanilla-ts`.
