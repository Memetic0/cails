using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class SingleBinaryPublishTests(ITestOutputHelper output)
{
    private const long MaxNativeAotBinaryBytes = 18L * 1024 * 1024;
    private const double MaxColdStartupMs = 120.0;

    [Fact]
    public async Task BareDotnetPublishReleaseAutoBuildsFrontendAndEmbedsAssetsIntoStandaloneNativeAotBinary()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-aot-publish");
        var isolatedDir = CliTestHarness.CreateTempDir("cails-aot-isolated");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var initRc = await app.RunAsync(
                ["init", "AotSample", "-t", "react-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                stdout, stderr);
            Assert.Equal(0, initRc);

            // Install the real react-ts frontend dependencies via offline Bun cache so bare `dotnet publish -c Release`
            // executes the real CailsPreCompileBindingsForFrontend -> CailsBuildFrontend (tsc + vite build) -> CailsEmbedFrontendAssets pipeline.
            var frontendDir = Path.Combine(tempRoot, "frontend");
            var bunEnv = CliTestHarness.CreateOfflineBunEnvironment();
            var installArgs = CliTestHarness.HasOfflineBunCache()
                ? "install --offline --backend=copyfile"
                : "install";
            var (instRc, instOut, instErr) = await CliTestHarness.RunProcessAsync("bun", installArgs, frontendDir, bunEnv);
            Assert.True(instRc == 0, $"Offline bun install failed:\n{instOut}\n{instErr}");

            var distDir = Path.Combine(frontendDir, "dist");
            if (Directory.Exists(distDir)) { Directory.Delete(distDir, recursive: true); }

            var csproj = Path.Combine(tempRoot, "src", "AotSample", "AotSample.csproj");
            var publishOut = Path.Combine(tempRoot, "publish-aot");
            var rid = ResolveRid();
            var cfgArg = CliTestHarness.BuildNuGetConfigArg();

            var publishArgs =
                $"publish \"{csproj}\" -c Release -r {rid} --self-contained true -p:CailsPublishMode=aot -p:TreatWarningsAsErrors=true -o \"{publishOut}\"{cfgArg}";

            var (pubRc, pubOut, pubErr) = await CliTestHarness.RunProcessAsync("dotnet", publishArgs, tempRoot, bunEnv, timeoutMs: 240_000);
            Assert.True(pubRc == 0, $"NativeAOT publish failed:\n{pubOut}\n{pubErr}");
            Assert.True(File.Exists(Path.Combine(distDir, "index.html")), "Expected bare dotnet publish -c Release to auto-build real react-ts dist/index.html.");
            Assert.True(Directory.EnumerateFiles(Path.Combine(distDir, "assets"), "*.js").Any(), "Expected Vite-bundled JS chunk under dist/assets.");

            var exeName = OperatingSystem.IsWindows() ? "AotSample.exe" : "AotSample";
            var exePath = Path.Combine(publishOut, exeName);
            Assert.True(File.Exists(exePath), $"Expected NativeAOT executable at '{exePath}'.");

            var binaryBytes = new FileInfo(exePath).Length;
            output.WriteLine($"NativeAOT binary size: {binaryBytes / (1024.0 * 1024.0):F2} MB ({binaryBytes:N0} bytes)");
            Assert.True(
                binaryBytes <= MaxNativeAotBinaryBytes,
                $"Stripped NativeAOT binary size {binaryBytes / (1024.0 * 1024.0):F2} MB exceeded 18 MB budget.");

            // Published NativeAOT binary must NOT embed compile-time TypeScript binding source strings.
            var exeData = File.ReadAllBytes(exePath);
            var marker = "Cails.Binding:GreetService.ts"u8;
            Assert.Equal(-1, exeData.AsSpan().IndexOf(marker));

            // Copy ONLY the standalone binary to an empty directory (zero wwwroot, zero .dlls) and verify cold launch.
            var isolatedExe = Path.Combine(isolatedDir, exeName);
            File.Copy(exePath, isolatedExe, overwrite: true);
            Assert.Single(Directory.GetFileSystemEntries(isolatedDir));

            double? coldFirstRunMs = null;
            var warmBestMs = double.MaxValue;
            for (var i = 0; i < 3; i++)
            {
                var sw = Stopwatch.StartNew();
                var (runRc, runOut, runErr) = await CliTestHarness.RunProcessAsync(isolatedExe, "--cails-smoke-verify", isolatedDir);
                sw.Stop();

                Assert.True(runRc == 0, $"Isolated NativeAOT run {i} failed:\n{runOut}\n{runErr}");
                Assert.Contains("AotSample smoke verify OK", runOut, StringComparison.Ordinal);
                Assert.Contains("assets=embedded", runOut, StringComparison.Ordinal);

                if (i == 0) { coldFirstRunMs = sw.Elapsed.TotalMilliseconds; }
                else { warmBestMs = Math.Min(warmBestMs, sw.Elapsed.TotalMilliseconds); }
            }

            output.WriteLine($"NativeAOT launch-to-ready: cold first run = {coldFirstRunMs:F1} ms, warm best = {warmBestMs:F1} ms");
            Assert.True(
                coldFirstRunMs <= MaxColdStartupMs,
                $"Cold first-run NativeAOT launch-to-ready {coldFirstRunMs:F1} ms exceeded {MaxColdStartupMs:F0} ms budget.");
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
            CliTestHarness.DeleteDirBestEffort(isolatedDir);
        }
    }

    private static string ResolveRid()
    {
        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        if (OperatingSystem.IsWindows()) { return $"win-{arch}"; }
        if (OperatingSystem.IsMacOS()) { return $"osx-{arch}"; }
        return $"linux-{arch}";
    }
}
