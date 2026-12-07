using System.Diagnostics;
using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Cails.Sdk.Bindings;
using Cails.Sdk.Tasks;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class GenerateBindingsCommandTests
{
    [Fact]
    public async Task GenerateBindingsUpdatesFrontendBindingsUnderTwoSecondsAndExtractsFromAssemblyMetadata()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-gen-bindings");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var initRc = await app.RunAsync(
                ["init", "BindingsSample", "-t", "vanilla-ts", "--pm", "bun", "-o", tempRoot, "--cails-root", repoRoot],
                stdout, stderr);
            Assert.Equal(0, initRc);

            var bindingsDir = Path.Combine(tempRoot, "frontend", "src", "bindings");
            Directory.Delete(bindingsDir, recursive: true);
            Assert.False(Directory.Exists(bindingsDir));

            var sw = Stopwatch.StartNew();
            var genRc = await app.RunAsync(["generate", "bindings", "--project", tempRoot], stdout, stderr);
            sw.Stop();

            Assert.Equal(0, genRc);
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"cails generate bindings took {sw.Elapsed.TotalMilliseconds:F0} ms (limit < 2000 ms).");
            Assert.True(File.Exists(Path.Combine(bindingsDir, "GreetService.ts")));
            Assert.True(File.Exists(Path.Combine(bindingsDir, "models.ts")));
            Assert.True(File.Exists(Path.Combine(bindingsDir, "codecs.ts")));
            Assert.True(File.Exists(Path.Combine(bindingsDir, "events.ts")));
            Assert.True(File.Exists(Path.Combine(bindingsDir, "schema.proto")));

            // Verify CailsEmitTypeScriptBindingsTask AssemblyPath PEReader extraction on compiled assembly.
            var csproj = Path.Combine(tempRoot, "src", "BindingsSample", "BindingsSample.csproj");
            var nugetArg = CliTestHarness.BuildNuGetConfigArg();
            var (buildRc, buildOut, buildErr) = await CliTestHarness.RunProcessAsync(
                "dotnet", $"build \"{csproj}\" -c Debug{nugetArg} -v:q -nologo", tempRoot);
            Assert.True(buildRc == 0, $"dotnet build failed:\n{buildOut}\n{buildErr}");

            var dllPath = Path.Combine(tempRoot, "src", "BindingsSample", "bin", "Debug", "net10.0", "BindingsSample.dll");
            var extracted = AssemblyBindingsExtractor.Extract(dllPath);
            Assert.Contains("GreetService.ts", extracted.Keys);
            Assert.Contains("schema.proto", extracted.Keys);

            var taskOutDir = Path.Combine(tempRoot, "task-bindings");
            var task = new CailsEmitTypeScriptBindingsTask
            {
                OutputDirectory = taskOutDir,
                AssemblyPath = dllPath,
                PruneOrphans = true,
            };

            Assert.True(task.Execute());
            Assert.Equal(extracted.Count, task.FilesChanged);
            Assert.True(File.Exists(Path.Combine(taskOutDir, "GreetService.ts")));
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
