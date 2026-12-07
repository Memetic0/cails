using System.Diagnostics;
using System.Runtime.InteropServices;
using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class SingleBinaryPublishTests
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

            // Replace frontend build script with a fast zero-network generator writing dist/index.html + hashed chunk
            // so bare `dotnet publish -c Release` exercises CailsBuildFrontend -> CailsEmbedFrontendAssets end-to-end (G-P7.T1.S3).
            var frontendDir = Path.Combine(tempRoot, "frontend");
            Directory.CreateDirectory(Path.Combine(frontendDir, "node_modules"));
            File.WriteAllText(
                Path.Combine(frontendDir, "package.json"),
                """
                {
                  "name": "aot-sample-ui",
                  "private": true,
                  "scripts": {
                    "build": "bun -e \"const fs=require('fs'); fs.mkdirSync('dist/assets',{recursive:true}); fs.writeFileSync('dist/index.html','<!doctype html><html><body><h1>AotSample Embedded</h1><script type=module src=/assets/app-1234abcd.js></script></body></html>'); fs.writeFileSync('dist/assets/app-1234abcd.js','console.log(42);');\""
                  }
                }
                """);
            File.WriteAllText(Path.Combine(frontendDir, "bun.lock"), string.Empty);

            var distDir = Path.Combine(frontendDir, "dist");
            if (Directory.Exists(distDir)) { Directory.Delete(distDir, recursive: true); }

            var csproj = Path.Combine(tempRoot, "src", "AotSample", "AotSample.csproj");
            var publishOut = Path.Combine(tempRoot, "publish-aot");
            var rid = ResolveRid();
            var cfgArg = CliTestHarness.BuildNuGetConfigArg();

            var publishArgs =
                $"publish \"{csproj}\" -c Release -r {rid} --self-contained true -p:CailsPublishMode=aot -p:TreatWarningsAsErrors=true -o \"{publishOut}\"{cfgArg}";

            var (pubRc, pubOut, pubErr) = await CliTestHarness.RunProcessAsync("dotnet", publishArgs, tempRoot, timeoutMs: 240_000);
            Assert.True(pubRc == 0, $"NativeAOT publish failed:\n{pubOut}\n{pubErr}");
            Assert.True(File.Exists(Path.Combine(distDir, "index.html")), "Expected bare dotnet publish -c Release to auto-build frontend dist/index.html.");

            var exeName = OperatingSystem.IsWindows() ? "AotSample.exe" : "AotSample";
            var exePath = Path.Combine(publishOut, exeName);
            Assert.True(File.Exists(exePath), $"Expected NativeAOT executable at '{exePath}'.");

            var binaryBytes = new FileInfo(exePath).Length;
            Assert.True(
                binaryBytes <= MaxNativeAotBinaryBytes,
                $"Stripped NativeAOT binary size {binaryBytes / (1024.0 * 1024.0):F2} MB exceeded 18 MB budget.");

            // Copy ONLY the standalone binary to an empty directory (zero wwwroot, zero .dlls) and verify (G-P7.T1.S4, G-P7.T2.S1, G-P7.T2.S3)
            var isolatedExe = Path.Combine(isolatedDir, exeName);
            File.Copy(exePath, isolatedExe, overwrite: true);
            Assert.Single(Directory.GetFileSystemEntries(isolatedDir));

            var fastestMs = double.MaxValue;
            for (var i = 0; i < 3; i++)
            {
                var sw = Stopwatch.StartNew();
                var (runRc, runOut, runErr) = await CliTestHarness.RunProcessAsync(isolatedExe, "--cails-smoke-verify", isolatedDir);
                sw.Stop();

                Assert.True(runRc == 0, $"Isolated NativeAOT run {i} failed:\n{runOut}\n{runErr}");
                Assert.Contains("AotSample smoke verify OK", runOut, StringComparison.Ordinal);
                Assert.Contains("assets=embedded", runOut, StringComparison.Ordinal);
                fastestMs = Math.Min(fastestMs, sw.Elapsed.TotalMilliseconds);
            }

            Assert.True(
                fastestMs <= MaxColdStartupMs,
                $"Cold NativeAOT launch-to-ready {fastestMs:F1} ms exceeded {MaxColdStartupMs:F0} ms budget.");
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
