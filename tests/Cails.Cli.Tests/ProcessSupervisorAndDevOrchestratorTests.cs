using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Cails.Cli.Dev;
using Cails.Cli.Dev.Types;
using Cails.Cli.Manifest;
using Cails.Cli.Parsing;
using Cails.Cli.Processes;
using Cails.Cli.Tests.Helpers;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class ProcessSupervisorAndDevOrchestratorTests(ITestOutputHelper output)
{
    [Fact]
    public async Task ProcessSupervisorLeavesZeroOrphanedChildOrGrandchildProcessesOnStop()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var tempDir = CliTestHarness.CreateTempDir("cails-proc-tree");
        try
        {
            var pidFile = Path.Combine(tempDir, "grandchild.pid");
            var scriptPath = Path.Combine(tempDir, "tree.sh");
            File.WriteAllText(scriptPath, $"""
                #!/bin/sh
                sleep 120 &
                GRANDCHILD=$!
                echo "$GRANDCHILD" > "{pidFile}"
                wait
                """);

            int rootPid;
            int grandchildPid;
            await using (var supervisor = new ProcessTreeSupervisor(registerOsSignals: false))
            {
                var handle = supervisor.StartShellCommand("tree", $"/bin/sh \"{scriptPath}\"", tempDir);
                rootPid = handle.ProcessId;

                var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
                while (!File.Exists(pidFile) && DateTimeOffset.UtcNow < deadline)
                {
                    await Task.Delay(25);
                }

                Assert.True(File.Exists(pidFile), "Grandchild PID file was not written.");
                grandchildPid = int.Parse(File.ReadAllText(pidFile).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture);
                Assert.True(IsProcessAlive(grandchildPid), "Grandchild should be alive before StopAllAsync.");

                await supervisor.StopAllAsync();
            }

            await Task.Delay(150);
            Assert.False(IsProcessAlive(rootPid), $"Root process {rootPid} survived supervisor shutdown.");
            Assert.False(IsProcessAlive(grandchildPid), $"Grandchild process {grandchildPid} survived supervisor shutdown (orphan!).");
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempDir);
        }
    }

    [Fact]
    public async Task DevOrchestratorRegeneratesBindingsRestartsHostUnderTwoSecondsAndRestoresWindowBounds()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-dev-e2e");
        var prevCfg = Environment.GetEnvironmentVariable("CAILS_NUGET_CONFIG");
        if (string.IsNullOrWhiteSpace(prevCfg) && File.Exists("/tmp/cails-sandbox-nuget.config"))
        {
            Environment.SetEnvironmentVariable("CAILS_NUGET_CONFIG", "/tmp/cails-sandbox-nuget.config");
        }

        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            var initOut = new StringWriter();
            var initErr = new StringWriter();

            var initRc = await app.RunAsync(
                ["init", "DevLiveApp", "-t", "vanilla-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                initOut, initErr);
            Assert.True(initRc == 0, $"init failed: {initErr}");

            // Write a lightweight HTTP server mimicking Vite HMR on the allocated {port} so cails dev tests run in <3s offline.
            var frontendDir = Path.Combine(tempRoot, "frontend");
            Directory.CreateDirectory(Path.Combine(frontendDir, "node_modules"));
            var devServerScript = Path.Combine(frontendDir, "mock-hmr-server.mjs");
            File.WriteAllText(devServerScript, """
                import http from "node:http";
                const port = Number(process.argv[2]);
                const server = http.createServer((_req, res) => {
                  res.writeHead(200, { "Content-Type": "text/html" });
                  res.end("<!doctype html><html><body>Mock HMR</body></html>");
                });
                server.listen(port, "127.0.0.1", () => console.log(`HMR listening on ${port}`));
                """);

            // Point cails.json devCommand at the local HTTP server with {port}.
            var manifestPath = Path.Combine(tempRoot, "cails.json");
            var manifestText = File.ReadAllText(manifestPath)
                .Replace("bun run dev --port {port} --strictPort", "node mock-hmr-server.mjs {port}", StringComparison.Ordinal);
            File.WriteAllText(manifestPath, manifestText);

            var loaded = ManifestLocator.Load(tempRoot);
            Assert.True(loaded.IsValid, string.Join("; ", loaded.Errors));

            var boundsFile = Path.Combine(tempRoot, ".cails", "dev-bounds.json");
            var readyFile = Path.Combine(tempRoot, ".cails", "dev-ready.json");

            var devOut = new StringWriter();
            var devErr = new StringWriter();
            using var devCts = new CancellationTokenSource();

            var orchestrator = new DevOrchestrator(loaded, new DevSessionOptions
            {
                WatchDebounce = TimeSpan.FromMilliseconds(50),
                WindowBoundsFilePath = boundsFile,
                RegisterOsSignals = false,
                ExtraHostEnvironment = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["CAILS_HEADLESS_MOCK"] = "1",
                    ["CAILS_DEV_READY_FILE"] = readyFile,
                    ["CAILS_DEV_SIMULATE_BOUNDS"] = "310,185,1180,760",
                },
            });

            var runTask = Task.Run(() => orchestrator.RunAsync(devOut, devErr, devCts.Token));

            // 1. Wait for initial host launch & simulated window move/resize to persist bounds.
            var firstReady = await WaitForReadyJsonAsync(readyFile, previousPid: null, TimeSpan.FromSeconds(30), runTask, devOut, devErr);
            Assert.True(firstReady.Pid > 0);
            Assert.Equal(310, firstReady.X);
            Assert.Equal(185, firstReady.Y);
            Assert.Equal(1180, firstReady.Width);
            Assert.Equal(760, firstReady.Height);
            Assert.StartsWith("http://127.0.0.1:", firstReady.DevUrl, StringComparison.Ordinal);
            Assert.True(DevWindowBoundsStore.TryLoad(boundsFile, out var savedBounds));
            Assert.Equal(new WindowBounds(310, 185, 1180, 760), savedBounds);

            // 2. Edit GreetService.cs adding a new method signature and measure live binding sync + host restart latency!
            var greetServicePath = Path.Combine(tempRoot, "src", "DevLiveApp", "Services", "GreetService.cs");
            var updatedService = File.ReadAllText(greetServicePath).Replace(
                "return reply;\n    }\n}",
                "return reply;\n    }\n\n    public string Farewell(string who) => $\"Goodbye, {who}!\";\n}",
                StringComparison.Ordinal);

            var reloadSw = Stopwatch.StartNew();
            File.WriteAllText(greetServicePath, updatedService);

            var secondReady = await WaitForReadyJsonAsync(readyFile, previousPid: firstReady.Pid, TimeSpan.FromSeconds(10), runTask, devOut, devErr);
            reloadSw.Stop();

            output.WriteLine($"Live C# edit -> bindings update + host restart took {reloadSw.Elapsed.TotalMilliseconds:F0} ms");
            Assert.True(
                reloadSw.Elapsed < TimeSpan.FromSeconds(2),
                $"Expected live binding sync + host restart in < 2000 ms, took {reloadSw.Elapsed.TotalMilliseconds:F0} ms.\nstdout:\n{devOut}\nstderr:\n{devErr}");

            // Verify bindings/*.ts was updated atomically with the new method signature.
            var greetTs = File.ReadAllText(Path.Combine(frontendDir, "src", "bindings", "GreetService.ts"));
            Assert.Contains("static async farewell(who: string", greetTs, StringComparison.Ordinal);

            // Verify restarted host restored exact previous coordinates & dimensions (G-P6.T3.S3).
            Assert.NotEqual(firstReady.Pid, secondReady.Pid);
            Assert.Equal(310, secondReady.X);
            Assert.Equal(185, secondReady.Y);
            Assert.Equal(1180, secondReady.Width);
            Assert.Equal(760, secondReady.Height);

            // 3. Shutdown dev orchestrator and verify zero surviving processes.
            await devCts.CancelAsync();
            var exitCode = await runTask;
            Assert.Equal(0, exitCode);
            await Task.Delay(150);
            Assert.False(IsProcessAlive(firstReady.Pid));
            Assert.False(IsProcessAlive(secondReady.Pid));
        }
        finally
        {
            Environment.SetEnvironmentVariable("CAILS_NUGET_CONFIG", prevCfg);
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }

    private static async Task<(int Pid, int X, int Y, int Width, int Height, string DevUrl)> WaitForReadyJsonAsync(
        string readyFile, int? previousPid, TimeSpan timeout, Task<int> runTask, StringWriter devOut, StringWriter devErr)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (runTask.IsCompleted)
            {
                var exMsg = runTask.Exception?.ToString() ?? $"exitCode={runTask.Result}";
                throw new InvalidOperationException(
                    $"DevOrchestrator exited early ({exMsg}).\nstdout:\n{devOut}\nstderr:\n{devErr}");
            }

            if (File.Exists(readyFile))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(readyFile));
                    var root = doc.RootElement;
                    var pid = root.GetProperty("pid").GetInt32();
                    if (previousPid is null || pid != previousPid.Value)
                    {
                        return (
                            pid,
                            root.GetProperty("x").GetInt32(),
                            root.GetProperty("y").GetInt32(),
                            root.GetProperty("width").GetInt32(),
                            root.GetProperty("height").GetInt32(),
                            root.GetProperty("devUrl").GetString() ?? string.Empty);
                    }
                }
                catch (IOException) { }
                catch (JsonException) { }
            }

            await Task.Delay(25);
        }

        throw new TimeoutException(
            $"Timed out waiting for host ready file '{readyFile}' (previousPid={previousPid}).\nstdout:\n{devOut}\nstderr:\n{devErr}");
    }

    private static bool IsProcessAlive(int pid)
    {
        if (OperatingSystem.IsLinux())
        {
            var statPath = $"/proc/{pid}/stat";
            if (!File.Exists(statPath))
            {
                return false;
            }

            try
            {
                var stat = File.ReadAllText(statPath);
                var rparen = stat.LastIndexOf(')');
                if (rparen >= 0 && rparen + 2 < stat.Length && stat[rparen + 2] == 'Z')
                {
                    return false;
                }
            }
            catch (IOException)
            {
                return false;
            }
        }

        try
        {
            using var proc = Process.GetProcessById(pid);
            return !proc.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
