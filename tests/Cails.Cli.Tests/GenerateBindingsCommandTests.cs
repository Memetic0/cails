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

    [Fact]
    public async Task GenerateBindingsResolvesCrossProjectReferencesIncludingSystemPrefixedAssemblies()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-gen-crossproj");
        try
        {
            var contractsDir = Path.Combine(tempRoot, "src", "SystemContracts");
            var hostDir = Path.Combine(tempRoot, "src", "AppHost");
            var bindingsDir = Path.Combine(tempRoot, "frontend", "src", "bindings");
            Directory.CreateDirectory(contractsDir);
            Directory.CreateDirectory(hostDir);
            Directory.CreateDirectory(bindingsDir);

            File.WriteAllText(Path.Combine(tempRoot, "cails.json"), """
                {
                  "name": "CrossProjApp",
                  "identifier": "com.example.crossproj",
                  "version": "1.0.0",
                  "backend": { "project": "src/AppHost/AppHost.csproj", "aot": true },
                  "frontend": {
                    "dir": "frontend",
                    "packageManager": "pnpm",
                    "buildCommand": "pnpm run build",
                    "devCommand": "pnpm run dev",
                    "distDir": "frontend/dist",
                    "bindingsOutDir": "frontend/src/bindings"
                  }
                }
                """);

            File.WriteAllText(Path.Combine(contractsDir, "SystemContracts.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(contractsDir, "Contracts.cs"), """
                using Cails.Core.Attributes;
                using Cails.Core.Exceptions;
                using Cails.Core.Mediator.Types;

                namespace SystemContracts;

                public enum ContractState { Pending = 1, Active = 2 }

                public sealed record SharedRecord(string Id, ContractState State);

                [CailsErrorCode("CONTRACT_ERR")]
                public sealed class ContractFailureException(string msg) : CailsException("CONTRACT_ERR", msg);

                [CailsEvent("contracts:updated")]
                public sealed record ContractUpdatedEvent(string Id) : INotification;
                """);

            File.WriteAllText(Path.Combine(hostDir, "AppHost.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
                  <ItemGroup>
                    <ProjectReference Include="../SystemContracts/SystemContracts.csproj" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(hostDir, "HostService.cs"), """
                using Cails.Core.Attributes;
                using SystemContracts;

                namespace AppHost;

                [CailsService]
                public sealed class HostService
                {
                    public SharedRecord GetRecord(string id) => new(id, ContractState.Active);
                }
                """);

            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            var rc = await app.RunAsync(["generate", "bindings", "--project", tempRoot], stdout, stderr);

            Assert.True(rc == 0, $"generate bindings failed: {stderr}");
            var serviceTs = File.ReadAllText(Path.Combine(bindingsDir, "HostService.ts"));
            var modelsTs = File.ReadAllText(Path.Combine(bindingsDir, "models.ts"));
            var errorsTs = File.ReadAllText(Path.Combine(bindingsDir, "errors.ts"));
            var eventsTs = File.ReadAllText(Path.Combine(bindingsDir, "events.ts"));

            Assert.Contains("getRecord", serviceTs, StringComparison.Ordinal);
            Assert.Contains("SharedRecord", serviceTs, StringComparison.Ordinal);
            Assert.Contains("export interface SharedRecord", modelsTs, StringComparison.Ordinal);
            Assert.Contains("export enum ContractState", modelsTs, StringComparison.Ordinal);
            Assert.Contains("CONTRACT_ERR", errorsTs, StringComparison.Ordinal);
            Assert.Contains("contracts:updated", eventsTs, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
