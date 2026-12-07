# Binary gRPC Bridge, Mediator & Roslyn Codegen

Cails replaces localhost HTTP/WebSocket RPC servers with an in-memory, **zero-network binary gRPC + Protobuf v3 bridge** backed by Roslyn incremental source generation.

## Defining a Service and Protobuf Contracts

Annotate any DI-managed service with `[CailsService]` and assign deterministic `[CailsField(n)]` tags to record properties. `Cails.Generators` emits AOT-safe binary Protobuf encoders/decoders, `IServiceInvokerRegistrar` wiring, and matching TypeScript client modules at compile time.

```csharp compile-check
using System.Runtime.CompilerServices;
using Cails.Core.Attributes;
using Cails.Core.Mediator;
using Cails.Core.Mediator.Types;

namespace BridgeGuideSample;

public sealed record NoteReply(
    [property: CailsField(1)] string Id,
    [property: CailsField(2)] int WordCount);

[CailsEvent("notes:saved")]
public sealed record NoteSavedEvent(
    [property: CailsField(1)] string Id,
    [property: CailsField(2)] int WordCount) : INotification;

[CailsService]
public sealed class NoteBridgeService(IMediator mediator)
{
    private int _counter;

    public async ValueTask<NoteReply> SaveAsync(string title, string body, CancellationToken ct = default)
    {
        var id = $"note-{Interlocked.Increment(ref _counter)}";
        var words = body.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        await mediator.PublishAsync(new NoteSavedEvent(id, words), ct: ct).ConfigureAwait(false);
        return new NoteReply(id, words);
    }

    public async IAsyncEnumerable<int> StreamProgressAsync(
        int steps,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        for (var i = 1; i <= steps && !ct.IsCancellationRequested; i++)
        {
            yield return i;
            await Task.Delay(5, ct).ConfigureAwait(false);
        }
    }
}
```

## Wire Protocol Contract

Every call across `WebView2`, `WKWebView`, or `WebKit2GTK` uses a length-prefixed **5-byte gRPC frame** (`1-byte flags (must be 0x00) + 4-byte big-endian payload length + Protobuf v3 bytes`) with strict UTF-8 decoding, a **16 MiB maximum payload cap**, and a **64-level Protobuf recursion depth limit**:

| Ordinal | Wire Kind | Direction | Purpose |
| :--- | :--- | :--- | :--- |
| `1` | `UnaryCall` | JS -> C# | Invokes `/ServiceName/MethodName` with Protobuf request payload |
| `2` | `ServerStreamCall` | JS -> C# | Opens an `IAsyncEnumerable<T>` server stream |
| `3` | `UnaryReply` | C# -> JS | Returns binary Protobuf response bytes |
| `4` | `StreamData` | C# -> JS | Ordered Protobuf stream item (`seq = 0, 1, 2, ...`) |
| `5` | `Trailers` | C# -> JS | Terminal gRPC status (`Ok`, `Cancelled`, `InvalidArgument`, `Internal`) |
| `6` | `Cancel` | JS -> C# | Cancels the linked `CancellationTokenSource` for an active call/stream |
| `7` | `Notification` | Bidirectional | First-party `IMediator` pub/sub topic event |

## Supported DTO Shapes, Binary Fields, Null Sentinels, and Diagnostics

`Cails.Generators` and `cails generate bindings` support:

- **Positional and property-initialized DTOs:** Positional `record` types as well as classes/records using `{ get; set; }`, `{ get; init; }`, and C# `required` properties decorated with `[CailsField(n)]`.
- **Nullable returns, properties, and optional defaults:** Unary and streaming methods may return nullable value types (`Task<int?>`, `ValueTask<T?>`, `IAsyncEnumerable<int?>`), and nullable DTO properties (`T?`) map to optional Proto3 fields and `T | null` in TypeScript. For nullable parameters with non-null C# defaults (e.g., `string? tag = "default"`), generated bindings emit a companion boolean null-sentinel field (`1000 + FieldTag`) so passing `null` from TypeScript is preserved distinctly from omitting (`undefined`) the argument.
- **Raw binary DTO properties:** `byte[]` and `ReadOnlyMemory<byte>` parameters, returns, and DTO fields encode as Proto3 `bytes` and map directly to `Uint8Array` in TypeScript without Base64 overhead inside the Protobuf payload.
- **64-bit and 128-bit integer precision:** Annotate `long` or `ulong` DTO properties with `[CailsInt64AsString]` to emit decimal `string` values in TypeScript (`writeInt64Field` / `writeUInt64Field` and `readInt64String` / `readUInt64String`). `Int128` and `UInt128` always serialize as decimal `string` across the wire.
- **Polymorphism & cross-namespace disambiguation:** `[JsonPolymorphic]` / `[JsonDerivedType]` unions are discovered regardless of declaration or traversal order, and cross-namespace DTO simple-name collisions are disambiguated automatically (`CAILS006`).
- **Publish-time metadata stripping & `protoc`-valid schema:** `Cails.Generators` emits a `protoc`-compatible `schema.proto` alongside TypeScript bindings. During `PublishAot` / `PublishSingleFile` builds (`CailsStripBindingsMetadata=true`), compile-time `[AssemblyMetadata("Cails.Binding:*")]` source attributes are stripped from the final binary after the pre-compile binding pass finishes.
- **Roslyn analyzer diagnostics (`CAILS001`–`CAILS006`):** `CAILS001` (Error: unsupported type), `CAILS002` (Error: duplicate exposed method name), `CAILS003` (Warning: streaming method missing `CancellationToken` or semantic blocking call such as `Task.Result`/`Task.Wait`/`Thread.Sleep`), `CAILS004` (Error: non-trailing `CancellationToken`), `CAILS005` (Error: invalid, reserved, or duplicate `[CailsField]` tag), and `CAILS006` (Warning: cross-namespace DTO simple-name collision disambiguated with namespace prefix).
- **Transitive project and NuGet type discovery:** Standalone `cails generate bindings` resolves `[CailsService]` types, shared DTOs, and enums across transitive `<ProjectReference>` projects and `project.assets.json` NuGet dependencies, and refreshes any vendored `@cails/runtime` files when present.

## Consuming Generated TypeScript Bindings

Generated bindings in `frontend/src/bindings/` depend on `@cails/runtime` (`<= 6 KB` gzipped IIFE bootstrap):

```ts
import { NoteBridgeService, onCailsEvent } from "./bindings";

const reply = await NoteBridgeService.saveAsync("Roadmap", "Zero network ports");
const controller = new AbortController();

for await (const step of NoteBridgeService.streamProgressAsync(5, { signal: controller.signal })) {
  console.log("Step:", step);
}

const unsub = onCailsEvent("notes:saved", (payload) => console.log(payload.id, payload.wordCount));
unsub();
```

## Related Guides

- [Quickstart Guide](./quickstart.md)
- [Security Model](./security-model.md)
- [Wails to Cails Migration Guide](./wails-to-cails-migration.md)
