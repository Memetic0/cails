using System.Diagnostics;
using Cails.Core.Hosting;
using Cails.Generators.Tests.Helpers;
using Cails.Sdk.Bindings;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Generators.Tests.TypeScript;

public sealed class TypeScriptCompilerAndMtimeTests(ITestOutputHelper output)
{
    [Fact]
    public void GeneratedTypeScriptPassesStrictTscAndAtomicWriterPreservesMtimesAndPrunesOrphans()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "cails-ts-strict-" + Guid.NewGuid().ToString("N"));
        var bindingsDir = Path.Combine(tempDir, "bindings");
        try
        {
            var files = CailsGeneratedBindingsManifest.Files;
            Assert.Contains("models.ts", files.Keys);
            Assert.Contains("codecs.ts", files.Keys);
            Assert.Contains("errors.ts", files.Keys);
            Assert.Contains("events.ts", files.Keys);
            Assert.Contains("index.ts", files.Keys);
            Assert.Contains("schema.proto", files.Keys);
            Assert.Contains("RoundTripService.ts", files.Keys);

            var initialChanges = TypeScriptAtomicWriter.WriteAll(bindingsDir, files, pruneOrphans: true);
            Assert.Equal(files.Count, initialChanges);

            // Verify LF-only line endings on all emitted files.
            foreach (var rel in files.Keys)
            {
                var content = File.ReadAllText(Path.Combine(bindingsDir, rel));
                Assert.DoesNotContain("\r\n", content, StringComparison.Ordinal);
            }

            // Backdate mtimes and plant an orphan .ts file, then re-run WriteAll with identical content.
            var backdated = DateTime.UtcNow.AddSeconds(-30);
            var originalMtimes = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            foreach (var rel in files.Keys)
            {
                var path = Path.Combine(bindingsDir, rel);
                File.SetLastWriteTimeUtc(path, backdated);
                originalMtimes[rel] = File.GetLastWriteTimeUtc(path);
            }

            var orphanPath = Path.Combine(bindingsDir, "ObsoleteService.ts");
            File.WriteAllText(orphanPath, "// stale orphan\n");

            var secondChanges = TypeScriptAtomicWriter.WriteAll(bindingsDir, files, pruneOrphans: true);
            Assert.Equal(1, secondChanges); // Only orphan deletion
            Assert.False(File.Exists(orphanPath));

            foreach (var (rel, expectedMtime) in originalMtimes)
            {
                var actualMtime = File.GetLastWriteTimeUtc(Path.Combine(bindingsDir, rel));
                Assert.Equal(expectedMtime, actualMtime);
            }

            // Re-run again with no orphan: zero disk writes.
            Assert.Equal(0, TypeScriptAtomicWriter.WriteAll(bindingsDir, files, pruneOrphans: true));

            // Write type-level narrowing assertions and compile under `tsc --noEmit --strict --noUncheckedIndexedAccess`.
            var repoRoot = RoslynTestHost.FindRepoRoot();
            var runtimeEntry = Path.Combine(repoRoot, "packages", "@cails", "runtime", "src", "index.ts").Replace('\\', '/');

            File.WriteAllText(Path.Combine(tempDir, "typecheck-assertions.ts"), """
                import {
                  RoundTripService,
                  isKnownCailsError,
                  onCailsEvent,
                  emitCailsEvent,
                  type FieldErrorDetails,
                  type TaskProgressEvent,
                  type GeoShape,
                } from "./bindings";

                function assertType<T>(_val: T): void {}

                function verifyErrorNarrowing(err: unknown): void {
                  if (isKnownCailsError(err, "EMPTY_NAME")) {
                    const code: "EMPTY_NAME" = err.code;
                    const details: FieldErrorDetails = err.details;
                    assertType<string>(details.fieldName);
                    assertType<number>(details.minLength);
                    assertType<string>(code);
                  }
                }

                function verifyEventTyping(): void {
                  const unsub = onCailsEvent("task:progress", (ev) => {
                    assertType<TaskProgressEvent>(ev);
                    assertType<string>(ev.jobId);
                    assertType<number>(ev.percent);
                  });
                  emitCailsEvent("task:progress", { jobId: "j1", percent: 50 });
                  unsub();
                }

                async function verifyServiceSignatures(): Promise<void> {
                  const s: string = await RoundTripService.formatWithDefaults();
                  const shape: GeoShape = await RoundTripService.echoShapeAsync({ kind: "circle", radius: 5 });
                  assertType<string>(s);
                  assertType<GeoShape>(shape);
                }

                void verifyErrorNarrowing;
                void verifyEventTyping;
                void verifyServiceSignatures;
                """);

            File.WriteAllText(Path.Combine(tempDir, "tsconfig.json"), $$"""
                {
                  "compilerOptions": {
                    "target": "ES2022",
                    "module": "ESNext",
                    "moduleResolution": "bundler",
                    "allowImportingTsExtensions": true,
                    "strict": true,
                    "noUncheckedIndexedAccess": true,
                    "noImplicitOverride": true,
                    "noEmit": true,
                    "skipLibCheck": true,
                    "lib": ["ES2022", "DOM"],
                    "paths": {
                      "@cails/runtime": ["{{runtimeEntry}}"]
                    }
                  },
                  "include": ["bindings/**/*.ts", "typecheck-assertions.ts"]
                }
                """);

            var psi = new ProcessStartInfo("tsc", "--noEmit -p tsconfig.json")
            {
                WorkingDirectory = tempDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            using var proc = Process.Start(psi)!;
            var stdout = proc.StandardOutput.ReadToEnd();
            var stderr = proc.StandardError.ReadToEnd();
            Assert.True(proc.WaitForExit(30_000), "tsc timed out");
            if (proc.ExitCode != 0)
            {
                output.WriteLine("tsc stdout:\n" + stdout);
                output.WriteLine("tsc stderr:\n" + stderr);
            }

            Assert.Equal(0, proc.ExitCode);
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
