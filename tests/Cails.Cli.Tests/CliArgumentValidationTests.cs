using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

public sealed class CliArgumentValidationTests
{
    [Fact]
    public async Task InitAndBuildCommandsRejectInvalidApplicationIdentifierConfigurationAndRuntimeIdentifier()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-arg-validation");
        try
        {
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            // Invalid reverse-DNS --id must be rejected with exit code 2.
            var initRc = await app.RunAsync(
                ["init", "SecDemo", "--id", "com.evil\"; Environment.Exit(1); //", "-o", tempRoot],
                stdout, stderr);
            Assert.Equal(2, initRc);

            // Scaffold valid project, then verify invalid -c, -r, and --rid values return exit code 2.
            Assert.Equal(0, await app.RunAsync(
                ["init", "SecDemo", "-t", "vanilla-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", CliTestHarness.FindRepoRoot()],
                new StringWriter(), new StringWriter()));

            var badCfgRc = await app.RunAsync(["build", "--project", tempRoot, "--skip-frontend", "-c", "Release;evil"], stdout, stderr);
            Assert.Equal(2, badCfgRc);

            var badRidRc = await app.RunAsync(["build", "--project", tempRoot, "--skip-frontend", "-r", "linux-x64 --evil"], stdout, stderr);
            Assert.Equal(2, badRidRc);

            var badLongRidRc = await app.RunAsync(["build", "--project", tempRoot, "--skip-frontend", "--rid", "linux-x64;evil"], stdout, stderr);
            Assert.Equal(2, badLongRidRc);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
