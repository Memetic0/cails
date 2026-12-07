# Cails

**Native C# 14 / .NET 10 Desktop Application Framework (Wails Reimplementation)**

Cails pairs OS-native WebViews (`WebView2` on Windows, `WKWebView` on macOS, `WebKit2GTK 4.1` on Linux) with a **zero-network binary gRPC + Protobuf bridge**, first-party NativeAOT `IMediator`, Roslyn incremental TypeScript codegen, and single-binary Brotli asset embedding (`embed.FS` parity).

- **Website & Docs**: [https://cails.e2e.one](https://cails.e2e.one)
- **Manifest Schema**: `https://cails.e2e.one/schemas/cails.v1.json`

## Quick Start

```bash
dotnet tool install -g Cails.Cli
cails doctor
cails init MyDesktopApp -t react-ts --pm bun
cd MyDesktopApp
cails dev
```

Build a stripped NativeAOT single binary (`<= 18 MB`, `<= 120 ms` cold start, full globalization enabled by default, compile-time binding metadata stripped, zero external `wwwroot` files) and package OS installers:

```bash
cails build
cails package --format deb     # or: appimage, app, dmg, nsis, exe
```

## Example Service

```csharp compile-check
using Cails.Core.Attributes;

namespace ReadmeSample;

public sealed record HelloReply(
    [property: CailsField(1)] string Message);

[CailsService]
public sealed class HelloService
{
    private readonly string _prefix = "Hello";

    public ValueTask<HelloReply> SayHelloAsync(string name, CancellationToken ct = default)
        => ValueTask.FromResult(new HelloReply($"{_prefix}, {name}!"));
}
```

## Documentation

- [Quickstart Guide](./docs/quickstart.md)
- [Binary gRPC Bridge, Mediator & Roslyn Codegen](./docs/bridge-and-codegen.md)
- [Security Model](./docs/security-model.md)
- [Wails to Cails Migration Guide](./docs/wails-to-cails-migration.md)

## Showcase Applications

- [MarkdownNotes](./samples/MarkdownNotes/Program.cs) — Multi-window Markdown notes with `IWindowManager`, `IDialogService`, `ITrayService`, and `IMediator`.
- [SystemMonitor](./samples/SystemMonitor/Program.cs) — Live process/GC telemetry over `IAsyncEnumerable<T>` binary gRPC streams.

## Packages

- **NuGet**: `Cails` (all-in-one metapackage), `Cails.Core`, `Cails.Assets`, `Cails.Generators`, `Cails.Sdk`, `Cails.Cli`, `Cails.Platform.Abstractions`, `Cails.Platform.Windows`, `Cails.Platform.MacOS`, `Cails.Platform.Linux`, `Cails.Platform.Mock`
- **npm**: `@cails/runtime`
