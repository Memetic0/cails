using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class SdkBindingsBeforeFrontendBuildTests
{
    [Fact]
    public async Task CleanMsBuildEmitsTypeScriptBindingsBeforeRunningFrontendBuild()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-sdk-bindings-order");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            Assert.Equal(0, await app.RunAsync(
                ["init", "SdkOrderApp", "-t", "vanilla-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                new StringWriter(), new StringWriter()));

            // Delete generated bindings & dist, then run MSBuild with CailsAutoBuildFrontend=true and a script
            // that fails if src/bindings/GreetService.ts does not already exist before frontend bundling starts.
            var frontendDir = Path.Combine(tempRoot, "frontend");
            var bindingsDir = Path.Combine(frontendDir, "src", "bindings");
            var distDir = Path.Combine(frontendDir, "dist");
            if (Directory.Exists(bindingsDir)) { Directory.Delete(bindingsDir, recursive: true); }
            if (Directory.Exists(distDir)) { Directory.Delete(distDir, recursive: true); }
            Directory.CreateDirectory(Path.Combine(frontendDir, "node_modules"));

            var checkScript = Path.Combine(frontendDir, "verify-bindings.mjs");
            File.WriteAllText(checkScript, """
                import fs from "node:fs";
                if (!fs.existsSync("src/bindings/GreetService.ts")) {
                  console.error("MISSING_BINDINGS_BEFORE_FRONTEND_BUILD");
                  process.exit(42);
                }
                fs.mkdirSync("dist", { recursive: true });
                fs.writeFileSync("dist/index.html", "<!doctype html><html><body>BindingsBeforeFrontendOK</body></html>");
                """);

            var csprojPath = Path.Combine(tempRoot, "src", "SdkOrderApp", "SdkOrderApp.csproj");
            var nugetArg = File.Exists("/tmp/cails-sandbox-nuget.config") ? " --configfile \"/tmp/cails-sandbox-nuget.config\"" : string.Empty;
            var (resRc, resOut, resErr) = await CliTestHarness.RunProcessAsync("dotnet", $"restore \"{csprojPath}\"{nugetArg}", tempRoot);
            Assert.True(resRc == 0, $"restore failed:\n{resOut}\n{resErr}");

            var (bldRc, bldOut, bldErr) = await CliTestHarness.RunProcessAsync(
                "dotnet",
                $"build \"{csprojPath}\" -c Release --no-restore -p:CailsAutoBuildFrontend=true -p:CailsFrontendBuildCommand=\"node verify-bindings.mjs\"",
                tempRoot);
            Assert.True(bldRc == 0, $"Clean MSBuild with CailsPreCompileBindingsForFrontend failed:\n{bldOut}\n{bldErr}");
            Assert.True(File.Exists(Path.Combine(bindingsDir, "GreetService.ts")));
            Assert.True(File.Exists(Path.Combine(distDir, "index.html")));
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
