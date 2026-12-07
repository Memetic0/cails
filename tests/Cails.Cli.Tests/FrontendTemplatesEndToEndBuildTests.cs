using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Cli.Tests;

public sealed class FrontendTemplatesEndToEndBuildTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("react-ts")]
    [InlineData("vue-ts")]
    [InlineData("angular-ts")]
    [InlineData("svelte-ts")]
    [InlineData("solid-ts")]
    [InlineData("vanilla-ts")]
    public async Task FrontendTemplateScaffoldsInstallsTypechecksAndBundlesCleanly(string template)
    {
        var tempRoot = CliTestHarness.CreateTempDir($"cails-tmpl-{template}");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var projectName = "App" + template.Replace("-", string.Empty, StringComparison.Ordinal);
            var initRc = await app.RunAsync(
                ["init", projectName, "-t", template, "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                stdout, stderr);
            Assert.True(initRc == 0, $"cails init ({template}) failed:\n{stderr}");

            var frontendDir = Path.Combine(tempRoot, "frontend");
            var bindingsDir = Path.Combine(frontendDir, "src", "bindings");
            Assert.True(File.Exists(Path.Combine(bindingsDir, "GreetService.ts")));
            Assert.True(File.Exists(Path.Combine(bindingsDir, "events.ts")));
            Assert.True(File.Exists(Path.Combine(bindingsDir, "schema.proto")));

            if (template == "angular-ts")
            {
                var pkgJson = File.ReadAllText(Path.Combine(frontendDir, "package.json"));
                Assert.Contains("\"@angular/core\": \"^22.0.0\"", pkgJson, StringComparison.Ordinal);
                Assert.Contains("\"@angular/build\": \"^22.0.0\"", pkgJson, StringComparison.Ordinal);
                Assert.DoesNotContain("zone.js", pkgJson, StringComparison.Ordinal);
            }

            var bunEnv = CliTestHarness.CreateOfflineBunEnvironment();
            var installArgs = CliTestHarness.HasOfflineBunCache()
                ? "install --offline --backend=copyfile"
                : "install";

            var (instRc, instOut, instErr) = await CliTestHarness.RunProcessAsync("bun", installArgs, frontendDir, bunEnv);
            if (instRc != 0)
            {
                output.WriteLine($"[{template}] bun install stdout:\n{instOut}\nstderr:\n{instErr}");
            }

            Assert.Equal(0, instRc);

            var (tcRc, tcOut, tcErr) = await CliTestHarness.RunProcessAsync("bun", "run typecheck", frontendDir, bunEnv);
            if (tcRc != 0)
            {
                output.WriteLine($"[{template}] typecheck stdout:\n{tcOut}\nstderr:\n{tcErr}");
            }

            Assert.Equal(0, tcRc);

            var (buildRc, buildOut, buildErr) = await CliTestHarness.RunProcessAsync("bun", "run build", frontendDir, bunEnv);
            if (buildRc != 0)
            {
                output.WriteLine($"[{template}] build stdout:\n{buildOut}\nstderr:\n{buildErr}");
            }

            Assert.Equal(0, buildRc);

            var distDir = Path.Combine(frontendDir, "dist");
            Assert.True(File.Exists(Path.Combine(distDir, "index.html")), $"[{template}] missing dist/index.html");
            var jsBundles = Directory.EnumerateFiles(distDir, "*.js", SearchOption.AllDirectories).ToArray();
            Assert.NotEmpty(jsBundles);
            output.WriteLine($"[{template}] verified: {jsBundles.Length} JS bundle(s) emitted into dist/");
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
