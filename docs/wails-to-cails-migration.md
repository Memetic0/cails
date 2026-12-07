# Wails to Cails Migration Guide

Cails brings the **Wails v2/v3** developer experience to **C# 14 / .NET 10** while upgrading the IPC bridge to binary Protobuf gRPC, Roslyn source generation, and NativeAOT single-binary compilation.

## Concept Mapping

| Go Wails Concept | Cails (.NET 10 / C# 14) Equivalent |
| :--- | :--- |
| `wails.json` | `cails.json` (`https://cails.e2e.one/schemas/cails.v1.json`) |
| `//go:embed all:frontend/dist` (`embed.FS`) | `Cails.Sdk` compile-time Brotli `<EmbeddedResource>` asset embedder (`EmbeddedAssetProvider`) |
| Native platform host selection | `builder.UseDefaultPlatform()` from the `Cails` metapackage (`using Cails.Hosting;`) |
| Bound Go struct (`Bind: []interface{}{app}`) | DI service annotated with `[CailsService]` + `builder.AddGeneratedServices()` |
| `runtime.EventsEmit` / `EventsOn` | First-party NativeAOT `IMediator.PublishAsync` + `[CailsEvent("topic")]` |
| `runtime.OpenFileDialog` / `SaveFileDialog` | `IDialogService.OpenFileAsync` / `SaveFileAsync` |
| `application.NewWebviewWindow()` | `IWindowManager.CreateMainAsync` / `CreateAsync` inside `app.OnReady(...)` |
| `wails dev` | `cails dev` (Vite/Angular HMR + incremental Roslyn rebuild + bounds persistence) |
| `wails build` | `cails build` (NativeAOT single binary with full globalization enabled by default) + `cails package` (`.deb`, `.app`, `.dmg`, NSIS) |

## Migrating Bound Methods and Events

In Go Wails, methods on a bound struct return values and emit string-keyed JSON events. In Cails, use `[CailsService]`, `[CailsField(n)]`, and `IMediator`:

```csharp compile-check
using Cails.Core.Attributes;
using Cails.Core.Mediator;
using Cails.Core.Mediator.Types;

namespace MigrationGuideSample;

public sealed record GreetResult(
    [property: CailsField(1)] string Greeting);

[CailsEvent("app:greeted")]
public sealed record AppGreetedEvent(
    [property: CailsField(1)] string Name) : INotification;

[CailsService]
public sealed class GreeterAppService(IMediator mediator)
{
    public async ValueTask<GreetResult> GreetAsync(string name, CancellationToken ct = default)
    {
        await mediator.PublishAsync(new AppGreetedEvent(name), ct: ct).ConfigureAwait(false);
        return new GreetResult($"Hello {name}, welcome to Cails!");
    }
}
```

## Migrating Asset Embedding (`embed.FS`)

In Go Wails, `//go:embed all:frontend/dist` embeds static files into the binary. With Cails, referencing `Cails` or `Cails.Sdk` automatically runs `CailsBuildFrontend` and `CailsEmbedFrontendAssets` on `dotnet publish -c Release` and `cails build`, attaching Brotli-compressed MSBuild `<EmbeddedResource>` manifest streams and emitting a compact `CailsEmbeddedAssets.g.cs` descriptor index (`FrozenDictionary<string, EmbeddedAssetInfo>`) plus a `[ModuleInitializer]` that registers `EmbeddedAssetProvider` into `EmbeddedAssetRegistry` before `Main()` runs.

Simply call `builder.Services.AddCailsBridge();` with zero manual asset plumbing!

## Related Guides

- [Quickstart Guide](./quickstart.md)
- [Bridge & Roslyn Codegen Guide](./bridge-and-codegen.md)
- [Security Model](./security-model.md)
