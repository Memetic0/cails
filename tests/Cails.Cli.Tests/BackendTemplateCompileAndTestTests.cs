using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class BackendTemplateCompileAndTestTests
{
    [Fact]
    public async Task ScaffoldedBackendSolutionCompilesAndPassesDotNetTestWithoutManualEdits()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-backend-tmpl");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var rc = await app.RunAsync(
                ["init", "StarterDesktop", "-t", "react-ts", "--pm", "pnpm", "-o", tempRoot, "--cails-root", repoRoot],
                stdout, stderr);
            Assert.True(rc == 0, $"cails init failed: {stderr}");

            var slnPath = Path.Combine(tempRoot, "StarterDesktop.sln");
            Assert.True(File.Exists(slnPath));

            var nugetArg = CliTestHarness.BuildNuGetConfigArg();
            var (restoreRc, restoreOut, restoreErr) = await CliTestHarness.RunProcessAsync(
                "dotnet", $"restore \"{slnPath}\"{nugetArg}", tempRoot);
            Assert.True(restoreRc == 0, $"dotnet restore failed:\n{restoreOut}\n{restoreErr}");

            var (testRc, testOut, testErr) = await CliTestHarness.RunProcessAsync(
                "dotnet", $"test \"{slnPath}\" --no-restore --logger \"console;verbosity=normal\"", tempRoot);
            Assert.True(testRc == 0, $"dotnet test failed:\n{testOut}\n{testErr}");
            Assert.Contains("GreetAsyncReturnsGreetingAndPublishesMediatorNotification", testOut, StringComparison.Ordinal);
            Assert.Contains("Passed", testOut, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
