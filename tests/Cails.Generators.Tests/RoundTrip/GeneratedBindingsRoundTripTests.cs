using System.Diagnostics;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Core.Bridge.Hosting;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Core.Mediator;
using Cails.Generators.Tests.Fixtures;
using Cails.Generators.Tests.Helpers;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Cails.Sdk.Bindings;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Generators.Tests.RoundTrip;

public sealed class GeneratedBindingsRoundTripTests(ITestOutputHelper output)
{
    [Fact]
    public async Task GeneratedTypeScriptAndGeneratedCSharpDispatchersRoundTripAllTwentyFiveScenariosAndErrors()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "cails-roundtrip-" + Guid.NewGuid().ToString("N"));
        var bindingsDir = Path.Combine(tempDir, "bindings");
        try
        {
            TypeScriptAtomicWriter.WriteAll(bindingsDir, CailsGeneratedBindingsManifest.Files, pruneOrphans: true);

            var repoRoot = RoslynTestHost.FindRepoRoot();

            // Link @cails/runtime into tempDir/node_modules/@cails/runtime so Bun resolves bare "@cails/runtime" imports natively.
            var nmScope = Path.Combine(tempDir, "node_modules", "@cails");
            Directory.CreateDirectory(nmScope);
            Directory.CreateSymbolicLink(Path.Combine(nmScope, "runtime"), Path.Combine(repoRoot, "packages", "@cails", "runtime"));

            File.WriteAllText(Path.Combine(tempDir, "runner.ts"), """
                import { CailsRuntimeClient, CailsError } from "@cails/runtime";
                import { RoundTripService, isKnownCailsError, emitCailsEvent, TaskPriority, LifecycleTag } from "./bindings";

                const listeners = new Set<(json: string) => void>();
                const transport = {
                  postMessage(json: string): void {
                    process.stdout.write("FRAME:" + json + "\n");
                  },
                  onMessage(handler: (json: string) => void): () => void {
                    listeners.add(handler);
                    return () => listeners.delete(handler);
                  },
                };

                (globalThis as unknown as { __cails: CailsRuntimeClient }).__cails = new CailsRuntimeClient(transport);

                // Pump incoming frames from C# over stdin.
                const decoder = new TextDecoder();
                let buf = "";
                (async () => {
                  for await (const chunk of Bun.stdin.stream()) {
                    buf += decoder.decode(chunk, { stream: true });
                    let nl = buf.indexOf("\n");
                    while (nl >= 0) {
                      const line = buf.slice(0, nl).trim();
                      buf = buf.slice(nl + 1);
                      if (line.length > 0) {
                        for (const fn of listeners) fn(line);
                      }
                      nl = buf.indexOf("\n");
                    }
                  }
                })();

                function assertEq(actual: unknown, expected: unknown, label: string): void {
                  const a = JSON.stringify(actual);
                  const e = JSON.stringify(expected);
                  if (a !== e) {
                    throw new Error(`Assertion failed [${label}]: expected ${e}, got ${a}`);
                  }
                }

                async function main(): Promise<void> {
                  // 1-14. Scalars, nullables, dates, GUID
                  const scalars = {
                    flag: true,
                    text: "Cails",
                    letter: "Z",
                    smallByte: 250,
                    smallShort: -1234,
                    wholeInt: 424242,
                    safeLong: 9007199254740990,
                    floatVal: 3.14159,
                    money: 199.95,
                    maybeInt: null,
                    maybeText: "present",
                    timestamp: "2026-12-06T20:00:00+00:00",
                    calendarDate: "2026-12-06",
                    correlationId: "12345678-1234-1234-1234-123456789abc",
                  };
                  const echoedScalars = await RoundTripService.echoScalars(scalars);
                  assertEq(echoedScalars.flag, true, "bool");
                  assertEq(echoedScalars.text, "Cails", "string");
                  assertEq(echoedScalars.letter, "Z", "char");
                  assertEq(echoedScalars.smallByte, 250, "byte");
                  assertEq(echoedScalars.smallShort, -1234, "short");
                  assertEq(echoedScalars.wholeInt, 424242, "int");
                  assertEq(echoedScalars.safeLong, 9007199254740990, "long");
                  assertEq(echoedScalars.floatVal, 3.14159, "double");
                  assertEq(echoedScalars.money, 199.95, "decimal");
                  assertEq(echoedScalars.maybeInt, null, "int? null");
                  assertEq(echoedScalars.maybeText, "present", "string? value");
                  assertEq(echoedScalars.calendarDate, "2026-12-06", "DateOnly");
                  assertEq(echoedScalars.correlationId, "12345678-1234-1234-1234-123456789abc", "Guid");

                  // 15. [CailsInt64AsString] > 53-bit precision preserved as string (signed long & unsigned ulong + Int128/UInt128)
                  const bigOut = await RoundTripService.echoBigInt("9223372036854775800");
                  assertEq(bigOut, "9223372036854775801", "Int64AsString");

                  const bigUOut = await RoundTripService.echoBigUInt("18446744073709551615");
                  assertEq(bigUOut, "18446744073709551615", "UInt64AsString max");

                  const i128Out = await RoundTripService.echoInt128("170141183460469231731687303715884105727");
                  assertEq(i128Out, "170141183460469231731687303715884105727", "Int128 string");

                  const u128Out = await RoundTripService.echoUInt128("340282366920938463463374607431768211455");
                  assertEq(u128Out, "340282366920938463463374607431768211455", "UInt128 string");

                  // 15b. { get; init; } + required + byte[] + ReadOnlyMemory<byte> + ulong DTO round-trip
                  const initDto = await RoundTripService.echoInitRequiredDto({
                    requiredName: "alpha",
                    optionalInit: "beta",
                    rawBytes: new Uint8Array([9, 8, 7]),
                    sliceBytes: new Uint8Array([1, 2, 3, 4]),
                    unsignedId: "18446744073709551615",
                  });
                  assertEq(initDto.requiredName, "alpha", "init requiredName");
                  assertEq(initDto.optionalInit, "beta", "init optionalInit");
                  assertEq(initDto.rawBytes instanceof Uint8Array, true, "dto byte[] instanceof Uint8Array");
                  assertEq(Array.from(initDto.rawBytes), [9, 8, 7], "dto byte[] content");
                  assertEq(initDto.sliceBytes instanceof Uint8Array, true, "dto ReadOnlyMemory<byte> instanceof Uint8Array");
                  assertEq(Array.from(initDto.sliceBytes), [1, 2, 3, 4], "dto ReadOnlyMemory<byte> content");
                  assertEq(initDto.unsignedId, "18446744073709551615", "dto ulong as string");

                  // 15c. Nullable value-type returns (Task<int?> & IAsyncEnumerable<int?>)
                  assertEq(await RoundTripService.echoNullableIntAsync(42), 42, "Task<int?> value");
                  assertEq(await RoundTripService.echoNullableIntAsync(null), null, "Task<int?> null");
                  const nullableStream: (number | null)[] = [];
                  for await (const nv of RoundTripService.streamNullableIntsAsync()) {
                    nullableStream.push(nv);
                  }
                  assertEq(nullableStream, [10, null, 30], "IAsyncEnumerable<int?>");

                  // 16-17. byte[] and ReadOnlyMemory<byte> <-> Uint8Array
                  const rev = await RoundTripService.reverseBytes(new Uint8Array([1, 2, 3, 4]));
                  assertEq(rev instanceof Uint8Array, true, "byte[] instanceof Uint8Array");
                  assertEq(Array.from(rev), [4, 3, 2, 1], "byte[] reversed");

                  const rom = await RoundTripService.echoReadOnlyMemory(new Uint8Array([10, 20, 30]));
                  assertEq(rom instanceof Uint8Array, true, "ReadOnlyMemory<byte> instanceof Uint8Array");
                  assertEq(Array.from(rom), [10, 20, 30], "ReadOnlyMemory<byte> content");

                  // 18-19. List & Dictionary
                  assertEq(await RoundTripService.echoList(["a", "b"]), ["a", "b"], "list");
                  assertEq(await RoundTripService.echoMap({ alpha: 1, beta: 2 }), { alpha: 1, beta: 2 }, "dict");

                  // 20-21. Numeric enum, string enum, generic PagedResult<ItemDto>
                  const paged = await RoundTripService.queryItemsAsync(TaskPriority.High, LifecycleTag.Active);
                  assertEq(paged.totalCount, 1, "PagedResult.totalCount");
                  assertEq(paged.items[0]?.priority, TaskPriority.High, "numeric enum");
                  assertEq(paged.items[0]?.tag, LifecycleTag.Active, "string enum");

                  // 22. Cyclic TreeNodeDto
                  const tree = await RoundTripService.echoTree({ name: "root", children: [{ name: "leaf", children: [] }] });
                  assertEq(tree.children[0]?.name, "leaf", "cyclic tree");

                  // 23. Polymorphic discriminated union
                  const shape = await RoundTripService.echoShapeAsync({ kind: "rect", width: 12, height: 8 });
                  assertEq(shape.kind, "rect", "polymorphic tag");
                  if (shape.kind === "rect") {
                    assertEq(shape.width, 12, "polymorphic width");
                  }

                  // 24. Omitted optional arguments applying exact C# compile-time defaults + CallContext
                  const formatted = await RoundTripService.formatWithDefaults();
                  assertEq(formatted, "MAIN:DEFAULT_PREFIX:7:HIGH", "default args + CallContext");

                  // Void & Task no-ops
                  await RoundTripService.voidNoOp();
                  await RoundTripService.taskNoOpAsync();

                  // 25. IAsyncEnumerable<T> stream
                  const streamed: number[] = [];
                  for await (const n of RoundTripService.streamNumbersAsync(5)) {
                    streamed.push(n);
                  }
                  assertEq(streamed, [0, 10, 20, 30, 40], "stream");

                  // 26. CailsException -> instanceof CailsError with code + structured details (unary)
                  let unaryCaught = false;
                  try {
                    await RoundTripService.greetOrThrowAsync("   ");
                  } catch (err) {
                    unaryCaught = true;
                    assertEq(err instanceof CailsError, true, "unary instanceof CailsError");
                    assertEq(isKnownCailsError(err, "EMPTY_NAME"), true, "unary isKnownCailsError");
                    if (isKnownCailsError(err, "EMPTY_NAME")) {
                      assertEq(err.details.fieldName, "name", "unary details.fieldName");
                      assertEq(err.details.minLength, 1, "unary details.minLength");
                    }
                  }
                  assertEq(unaryCaught, true, "unary error thrown");

                  // 27. CailsException -> instanceof CailsError mid-stream
                  let streamCaught = false;
                  try {
                    for await (const _n of RoundTripService.streamNumbersAsync(6, true)) {
                      // consume until error
                    }
                  } catch (err) {
                    streamCaught = true;
                    assertEq(err instanceof CailsError, true, "stream instanceof CailsError");
                    assertEq(isKnownCailsError(err, "STREAM_BOOM"), true, "stream isKnownCailsError");
                    if (isKnownCailsError(err, "STREAM_BOOM")) {
                      assertEq(err.details.fieldName, "index", "stream details.fieldName");
                      assertEq(err.details.minLength, 3, "stream details.minLength");
                    }
                  }
                  assertEq(streamCaught, true, "stream error thrown");

                  // 28. Binary Protobuf Mediator notification JS -> C# INotificationHandler<TaskProgressEvent>
                  emitCailsEvent("task:progress", { jobId: "bun-job-7", percent: 95 });
                  await new Promise((r) => setTimeout(r, 40));

                  process.stdout.write("DONE:OK\n");
                  process.exit(0);
                }

                main().catch((err) => {
                  process.stderr.write(String(err?.stack ?? err) + "\n");
                  process.exit(1);
                });
                """);

            // Boot real CailsApp with MockPlatformHost + builder.AddGeneratedServices() (ZERO manual delegate registration!)
            var progressTracker = new TaskProgressTracker();
            var builder = CailsApp.CreateBuilder();
            builder.UsePlatform(new MockPlatformHost());
            builder.Services.AddSingleton(progressTracker);
            builder.Services.AddCailsBridge(new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()));
            builder.AddGeneratedServices();
            await using var app = builder.Build();
            _ = app.Services.GetRequiredService<IBridgeHost>();

            // Verify Roslyn-generated Mediator request handler works with zero reflection!
            var mediator = app.Services.GetRequiredService<IMediator>();
            var checksum = await mediator.SendAsync(new ComputeChecksumQuery("abc"));
            Assert.Equal('a' + 'b' + 'c', checksum);

            var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("RoundTrip"), "main");

            var psi = new ProcessStartInfo("bun", "run runner.ts")
            {
                WorkingDirectory = tempDir,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            using var proc = Process.Start(psi)!;
            var writeLock = new SemaphoreSlim(1, 1);

            // Forward outbound C# frames to Bun stdin.
            var sentCursor = 0;
            using var pumpCts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var pumpTask = Task.Run(async () =>
            {
                while (!pumpCts.IsCancellationRequested && !proc.HasExited)
                {
                    var snapshot = win.MockWebView.SentMessagesToJs;
                    while (sentCursor < snapshot.Count)
                    {
                        var frameJson = snapshot[sentCursor++];
                        await writeLock.WaitAsync(pumpCts.Token).ConfigureAwait(false);
                        try
                        {
                            await proc.StandardInput.WriteLineAsync(frameJson).ConfigureAwait(false);
                            await proc.StandardInput.FlushAsync(pumpCts.Token).ConfigureAwait(false);
                        }
                        finally { writeLock.Release(); }
                    }

                    await Task.Delay(2, pumpCts.Token).ConfigureAwait(false);
                }
            }, pumpCts.Token);

            var doneOk = false;
            var stderrTask = proc.StandardError.ReadToEndAsync(pumpCts.Token);
            while (await proc.StandardOutput.ReadLineAsync(pumpCts.Token) is { } line)
            {
                if (line.StartsWith("FRAME:", StringComparison.Ordinal))
                {
                    var json = line["FRAME:".Length..];
                    await win.MockWebView.SimulateJsMessageAsync(json, new Uri("cails://app/"), pumpCts.Token);
                }
                else if (line == "DONE:OK")
                {
                    doneOk = true;
                }
            }

            await proc.WaitForExitAsync(pumpCts.Token);
            await pumpCts.CancelAsync();
            try { await pumpTask; } catch (OperationCanceledException) { }

            var stderr = await stderrTask;
            if (!string.IsNullOrWhiteSpace(stderr))
            {
                output.WriteLine("Bun stderr:\n" + stderr);
            }

            Assert.Equal(0, proc.ExitCode);
            Assert.True(doneOk, "Generated TypeScript round-trip runner did not complete cleanly.");
            Assert.Contains(progressTracker.Received, e => e.JobId == "bun-job-7" && e.Percent == 95);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
