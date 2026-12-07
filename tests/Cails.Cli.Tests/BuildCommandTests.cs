using Cails.Cli.Commands;
using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class BuildCommandTests
{
    [Fact]
    public void BuildPublishArgumentsEmitsAotAndSingleFileFlagsAccurately()
    {
        var aotArgs = BuildCommand.BuildPublishArguments("/tmp/App.csproj", "Release", "linux-x64", "/tmp/out", useAot: true);
        Assert.Contains("-p:PublishAot=true", aotArgs, StringComparison.Ordinal);
        Assert.Contains("--self-contained true", aotArgs, StringComparison.Ordinal);

        var sfArgs = BuildCommand.BuildPublishArguments("/tmp/App.csproj", "Release", "linux-x64", "/tmp/out", useAot: false);
        Assert.Contains("-p:PublishSingleFile=true", sfArgs, StringComparison.Ordinal);
        Assert.Contains("-p:PublishAot=false", sfArgs, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CailsBuildProducesRunnableSelfContainedBinaryAndWwwrootInBuildBin()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-build-e2e");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var initRc = await app.RunAsync(
                ["init", "BuildSample", "-t", "vanilla-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                stdout, stderr);
            Assert.Equal(0, initRc);

            // Install & build frontend using local offline Bun cache if present (or online in CI).
            var frontendDir = Path.Combine(tempRoot, "frontend");
            var bunEnv = CliTestHarness.CreateOfflineBunEnvironment();
            var installArgs = CliTestHarness.HasOfflineBunCache()
                ? "install --offline --backend=copyfile"
                : "install";

            var (instRc, instOut, instErr) = await CliTestHarness.RunProcessAsync("bun", installArgs, frontendDir, bunEnv);
            Assert.True(instRc == 0, $"bun install failed:\n{instOut}\n{instErr}");

            var (feRc, feOut, feErr) = await CliTestHarness.RunProcessAsync("bun", "run build", frontendDir, bunEnv);
            Assert.True(feRc == 0, $"bun run build failed:\n{feOut}\n{feErr}");

            // Run cails build (with --no-aot SingleFile self-contained mode and --skip-frontend since dist/ was just built).
            var prevCfg = Environment.GetEnvironmentVariable("CAILS_NUGET_CONFIG");
            if (string.IsNullOrWhiteSpace(prevCfg) && File.Exists("/tmp/cails-sandbox-nuget.config"))
            {
                Environment.SetEnvironmentVariable("CAILS_NUGET_CONFIG", "/tmp/cails-sandbox-nuget.config");
            }

            try
            {
                var buildRc = await app.RunAsync(["build", "--project", tempRoot, "--no-aot", "--skip-frontend"], stdout, stderr);
                Assert.True(buildRc == 0, $"cails build failed:\nstdout:\n{stdout}\nstderr:\n{stderr}");
            }
            finally
            {
                Environment.SetEnvironmentVariable("CAILS_NUGET_CONFIG", prevCfg);
            }

            var buildBin = Path.Combine(tempRoot, "build", "bin");
            var exeName = OperatingSystem.IsWindows() ? "BuildSample.exe" : "BuildSample";
            var exePath = Path.Combine(buildBin, exeName);
            Assert.True(File.Exists(exePath), $"Expected runnable binary at '{exePath}'.");
            Assert.True(File.Exists(Path.Combine(buildBin, "wwwroot", "index.html")), "Expected bundled frontend index.html in build/bin/wwwroot.");

            var (runRc, runOut, runErr) = await CliTestHarness.RunProcessAsync(exePath, "--cails-smoke-verify", buildBin);
            Assert.True(runRc == 0, $"Published binary failed smoke verify:\n{runOut}\n{runErr}");
            Assert.Contains("BuildSample smoke verify OK", runOut, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
