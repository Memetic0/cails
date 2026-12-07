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

Every call across `WebView2`, `WKWebView`, or `WebKit2GTK` uses a length-prefixed **5-byte gRPC frame** (`1-byte flags + 4-byte big-endian payload length + Protobuf v3 bytes`):

| Wire Kind | Direction | Purpose |
| :--- | :--- | :--- |
| `UnaryCall` | JS -> C# | Invokes `/ServiceName/MethodName` with Protobuf request payload |
| `UnaryReply` | C# -> JS | Returns binary Protobuf response bytes |
| `ServerStreamCall` | JS -> C# | Opens an `IAsyncEnumerable<T>` server stream |
| `StreamData` | C# -> JS | Ordered Protobuf stream item (`seq = 0, 1, 2, ...`) |
| `Trailers` | C# -> JS | Terminal gRPC status (`Ok`, `Cancelled`, `InvalidArgument`, `Internal`) |
| `Cancel` | JS -> C# | Cancels the linked `CancellationTokenSource` for an active call/stream |
| `Notification` | Bidirectional | First-party `IMediator` pub/sub topic event |

## Supported DTO Shapes, Binary Fields, and 64/128-bit Integers

`Cails.Generators` and `cails generate bindings` support:

- **Positional and property-initialized DTOs:** Positional `record` types as well as classes/records using `{ get; set; }`, `{ get; init; }`, and C# `required` properties decorated with `[CailsField(n)]`.
- **Nullable value-type returns and optional fields:** Unary and streaming methods may return nullable value types (`Task<int?>`, `ValueTask<T?>`, `IAsyncEnumerable<int?>`), and nullable DTO properties (`T?`) map to optional Proto3 fields and `T | undefined` in TypeScript.
- **Raw binary DTO properties:** `byte[]` and `ReadOnlyMemory<byte>` DTO fields encode as Proto3 `bytes` and map directly to `Uint8Array` in TypeScript without Base64 overhead inside the Protobuf payload.
- **64-bit and 128-bit integer precision:** Annotate `long` or `ulong` DTO properties with `[CailsInt64AsString]` to emit decimal `string` values in TypeScript (`writeInt64Field` / `writeUInt64Field` and `readInt64String` / `readUInt64String`). `Int128` and `UInt128` always serialize as decimal `string` across the wire.
- **Transitive project and NuGet type discovery:** Standalone `cails generate bindings` resolves `[CailsService]` types, shared DTOs, and enums across transitive `<ProjectReference>` projects and `project.assets.json` NuGet dependencies.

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
