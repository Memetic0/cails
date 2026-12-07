using System.Text;
using Cails.Cli.Dev;
using Cails.Cli.Dev.Types;
using Cails.Cli.Manifest;
using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class DevArtifactsOutputAndInstallLifecycleTests
{
    [Fact]
    public async Task DevCompilerResolvesArtifactsOutputPathAndDevOrchestratorInstallsDependenciesAndExitsWithHost()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-dev-artifacts-install");
        var prevCfg = Environment.GetEnvironmentVariable("CAILS_NUGET_CONFIG");
        if (string.IsNullOrWhiteSpace(prevCfg) && File.Exists("/tmp/cails-sandbox-nuget.config"))
        {
            Environment.SetEnvironmentVariable("CAILS_NUGET_CONFIG", "/tmp/cails-sandbox-nuget.config");
        }

        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            Assert.Equal(0, await app.RunAsync(
                ["init", "DevLifecycleApp", "-t", "vanilla-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                new StringWriter(), new StringWriter()));

            var frontendDir = Path.Combine(tempRoot, "frontend");
            var bindingsDir = Path.Combine(frontendDir, "src", "bindings");
            var csprojPath = Path.Combine(tempRoot, "src", "DevLifecycleApp", "DevLifecycleApp.csproj");

            // 1. Verify DevIncrementalCompiler resolves TargetPath under <UseArtifactsOutput>true</UseArtifactsOutput>.
            File.WriteAllText(
                Path.Combine(tempRoot, "Directory.Build.props"),
                "<Project><PropertyGroup><UseArtifactsOutput>true</UseArtifactsOutput></PropertyGroup></Project>\n",
                new UTF8Encoding(false));

            var compiler = new DevIncrementalCompiler(csprojPath, bindingsDir);
            Assert.True(await compiler.InitialBuildAsync(new StringWriter(), new StringWriter(), CancellationToken.None));
            Assert.True(File.Exists(compiler.OutputAssemblyPath));
            Assert.Contains("artifacts", compiler.OutputAssemblyPath, StringComparison.OrdinalIgnoreCase);

            // 2. Verify DevOrchestrator runs installCommand when node_modules is missing AND exits cleanly when host exits.
            var nodeModules = Path.Combine(frontendDir, "node_modules");
            if (Directory.Exists(nodeModules)) { Directory.Delete(nodeModules, recursive: true); }

            var installMarker = Path.Combine(frontendDir, "install-ran.txt");
            var mockInstall = Path.Combine(frontendDir, "mock-install.mjs");
            File.WriteAllText(mockInstall, """
                import fs from "node:fs";
                fs.mkdirSync("node_modules", { recursive: true });
                fs.writeFileSync("install-ran.txt", "ok");
                """);

            var mockServer = Path.Combine(frontendDir, "mock-dev.mjs");
            File.WriteAllText(mockServer, """
                import http from "node:http";
                const port = Number(process.argv[2]);
                http.createServer((_req, res) => { res.writeHead(200); res.end("ok"); }).listen(port, "127.0.0.1");
                """);

            var progPath = Path.Combine(tempRoot, "src", "DevLifecycleApp", "Program.cs");
            File.WriteAllText(
                progPath,
                """
                if (Environment.GetEnvironmentVariable("CAILS_EXIT_IMMEDIATELY") == "1") { return 0; }
                await Task.Delay(Timeout.Infinite);
                return 0;
                """);

            var manifestPath = Path.Combine(tempRoot, "cails.json");
            var manifestText = File.ReadAllText(manifestPath)
                .Replace("bun install", "node mock-install.mjs", StringComparison.Ordinal)
                .Replace("bun run dev --port {port} --strictPort", "node mock-dev.mjs {port}", StringComparison.Ordinal);
            File.WriteAllText(manifestPath, manifestText);

            var loaded = ManifestLocator.Load(tempRoot);
            Assert.True(loaded.IsValid, string.Join("; ", loaded.Errors));

            var orchestrator = new DevOrchestrator(loaded, new DevSessionOptions
            {
                RegisterOsSignals = false,
                ExtraHostEnvironment = new Dictionary<string, string>(StringComparer.Ordinal) { ["CAILS_EXIT_IMMEDIATELY"] = "1" },
            });

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var devRc = await orchestrator.RunAsync(new StringWriter(), new StringWriter(), cts.Token);
            Assert.Equal(0, devRc);
            Assert.True(File.Exists(installMarker), "Expected DevOrchestrator to execute installCommand when node_modules was missing.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("CAILS_NUGET_CONFIG", prevCfg);
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
