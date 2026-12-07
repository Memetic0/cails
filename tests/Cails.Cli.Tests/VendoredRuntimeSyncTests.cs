using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

public sealed class VendoredRuntimeSyncTests
{
    [Fact]
    public async Task GenerateBindingsRefreshesStaleVendoredRuntimeAssets()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-vendor-sync");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var initRc = await app.RunAsync(
                ["init", "VendorSyncApp", "-t", "vanilla-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                stdout, stderr);
            Assert.Equal(0, initRc);

            var vendorJs = Path.Combine(tempRoot, "frontend", "vendor", "@cails", "runtime", "index.js");
            var vendorDts = Path.Combine(tempRoot, "frontend", "vendor", "@cails", "runtime", "index.d.ts");
            var originalJs = await File.ReadAllTextAsync(vendorJs);
            var originalDts = await File.ReadAllTextAsync(vendorDts);

            await File.WriteAllTextAsync(vendorJs, "// stale-runtime-js");
            await File.WriteAllTextAsync(vendorDts, "// stale-runtime-dts");

            var genRc = await app.RunAsync(["generate", "bindings", "--project", tempRoot], stdout, stderr);
            Assert.Equal(0, genRc);

            Assert.Equal(originalJs, await File.ReadAllTextAsync(vendorJs));
            Assert.Equal(originalDts, await File.ReadAllTextAsync(vendorDts));
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
