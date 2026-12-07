using System.Runtime.InteropServices;
using System.Text;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class NuGetMetapackageIntegrationTests
{
    [Fact]
    public async Task ExternalConsumerRestoringLocalCailsMetapackageBuildsAndRunsStandaloneNativeAotApp()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-meta-consumer");
        var localFeed = Path.Combine(tempRoot, "feed");
        var consumerDir = Path.Combine(tempRoot, "app");
        var isolatedDir = Path.Combine(tempRoot, "isolated");
        var packagesCache = Path.Combine(tempRoot, "pkg-cache");

        try
        {
            Directory.CreateDirectory(localFeed);
            Directory.CreateDirectory(Path.Combine(consumerDir, "frontend", "dist"));
            Directory.CreateDirectory(isolatedDir);
            Directory.CreateDirectory(packagesCache);

            var repoRoot = CliTestHarness.FindRepoRoot();
            var packProjects = new[]
            {
                "src/Cails.Platform.Abstractions/Cails.Platform.Abstractions.csproj",
                "src/Cails.Assets/Cails.Assets.csproj",
                "src/Cails.Core/Cails.Core.csproj",
                "src/Cails.Platform.Windows/Cails.Platform.Windows.csproj",
                "src/Cails.Platform.MacOS/Cails.Platform.MacOS.csproj",
                "src/Cails.Platform.Linux/Cails.Platform.Linux.csproj",
                "src/Cails.Platform.Mock/Cails.Platform.Mock.csproj",
                "src/Cails.Generators/Cails.Generators.csproj",
                "src/Cails.Sdk/Cails.Sdk.csproj",
                "src/Cails/Cails.csproj",
            };

            var packEnv = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["HOME"] = tempRoot,
            };

            const string testVersion = "0.1.99-test";
            foreach (var relProj in packProjects)
            {
                var fullProj = Path.Combine(repoRoot, relProj);
                var (pkRc, pkOut, pkErr) = await CliTestHarness.RunProcessAsync(
                    "dotnet",
                    $"pack \"{fullProj}\" -c Release --no-build -p:PackageVersion={testVersion} -p:Version={testVersion} -o \"{localFeed}\"",
                    repoRoot,
                    packEnv);
                Assert.True(pkRc == 0, $"dotnet pack failed for {relProj}:\n{pkOut}\n{pkErr}");
            }

            Assert.True(File.Exists(Path.Combine(localFeed, $"Cails.{testVersion}.nupkg")));

            // Write isolated NuGet.Config pointing to localFeed + host global cache
            var hostNugetCache = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

            var nugetConfigPath = Path.Combine(consumerDir, "NuGet.Config");
            File.WriteAllText(
                nugetConfigPath,
                $"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="cails-local-feed" value="{localFeed}" />
                    <add key="host-cache" value="{hostNugetCache}" />
                  </packageSources>
                  <fallbackPackageFolders>
                    <add key="host-global-cache" value="{hostNugetCache}" />
                  </fallbackPackageFolders>
                </configuration>
                """,
                new UTF8Encoding(false));

            File.WriteAllText(
                Path.Combine(consumerDir, "frontend", "dist", "index.html"),
                "<!doctype html><html><body><h1>External Cails Consumer OK</h1></body></html>",
                new UTF8Encoding(false));

            var csprojPath = Path.Combine(consumerDir, "ExternalConsumer.csproj");
            File.WriteAllText(
                csprojPath,
                $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Exe</OutputType>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <LangVersion>14</LangVersion>
                    <CailsAutoBuildFrontend>false</CailsAutoBuildFrontend>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="Cails" Version="{testVersion}" />
                  </ItemGroup>
                </Project>
                """,
                new UTF8Encoding(false));

            File.WriteAllText(
                Path.Combine(consumerDir, "PingService.cs"),
                """
                using Cails.Core.Attributes;

                namespace ExternalConsumer;

                [CailsService]
                public sealed class PingService
                {
                    public ValueTask<string> PingAsync(string name, CancellationToken ct = default)
                        => ValueTask.FromResult($"pong:{name}");
                }
                """,
                new UTF8Encoding(false));

            File.WriteAllText(
                Path.Combine(consumerDir, "Program.cs"),
                """
                using Cails.Assets.Pipeline;
                using Cails.Assets.Pipeline.Types;
                using Cails.Assets.Providers;
                using Cails.Core.Bridge.Hosting;
                using Cails.Core.Bridge.Protobuf;
                using Cails.Core.Bridge.Protocol;
                using Cails.Core.Bridge.Protocol.Types;
                using Cails.Core.DependencyInjection;
                using Cails.Core.Hosting;
                using Cails.Platform.Abstractions.Windowing.Types;
                using Cails.Platform.Mock.Hosting;
                using Cails.Platform.Mock.Windowing;
                using Microsoft.Extensions.DependencyInjection;

                var builder = CailsApp.CreateBuilder(args);
                builder.Options.ApplicationName = "ExternalConsumer";
                builder.Options.ApplicationId = "com.cails.external.consumer";
                builder.UsePlatform(new MockPlatformHost());
                builder.Services.AddCailsBridge();
                builder.AddGeneratedServices();

                await using var app = builder.Build();
                _ = app.Services.GetRequiredService<IBridgeHost>();

                var pipeline = app.Services.GetRequiredService<IAssetPipeline>();
                var res = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/index.html"), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
                if (res.StatusCode != 200 || app.Services.GetRequiredService<IAssetProvider>() is not EmbeddedAssetProvider)
                {
                    Console.Error.WriteLine($"Embedded asset check failed: status={res.StatusCode}");
                    return 1;
                }

                var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("ExternalConsumer", InitialUri: new Uri("cails://app/")));
                var req = new ProtoWriter(16);
                req.WriteStringField(1, "nuget");
                var wire = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("p-1", "/PingService/PingAsync", req.ToArray()));
                await win.MockWebView.SimulateJsMessageAsync(wire, new Uri("cails://app/"));

                var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
                while (win.MockWebView.SentMessagesToJs.Count == 0 && DateTimeOffset.UtcNow < deadline) { await Task.Delay(5); }
                if (win.MockWebView.SentMessagesToJs.Count == 0)
                {
                    Console.Error.WriteLine("Generated PingService RPC returned no reply.");
                    return 1;
                }

                Console.WriteLine("ExternalConsumer NuGet NativeAOT OK");
                return 0;
                """,
                new UTF8Encoding(false));

            var rid = ResolveRid();
            var publishOut = Path.Combine(consumerDir, "publish");
            var env = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["HOME"] = tempRoot,
                ["NUGET_PACKAGES"] = packagesCache,
            };

            var (pubRc, pubOut, pubErr) = await CliTestHarness.RunProcessAsync(
                "dotnet",
                $"publish \"{csprojPath}\" -c Release -r {rid} --self-contained true -p:PublishAot=true --configfile \"{nugetConfigPath}\" -o \"{publishOut}\"",
                consumerDir,
                env,
                timeoutMs: 240_000);

            Assert.True(pubRc == 0, $"External consumer NativeAOT publish failed:\n{pubOut}\n{pubErr}");

            var exeName = OperatingSystem.IsWindows() ? "ExternalConsumer.exe" : "ExternalConsumer";
            var exePath = Path.Combine(publishOut, exeName);
            Assert.True(File.Exists(exePath), $"Expected NativeAOT executable at '{exePath}'.");

            var isolatedExe = Path.Combine(isolatedDir, exeName);
            File.Copy(exePath, isolatedExe, overwrite: true);

            var (runRc, runOut, runErr) = await CliTestHarness.RunProcessAsync(isolatedExe, string.Empty, isolatedDir);
            Assert.True(runRc == 0, $"External consumer binary failed:\n{runOut}\n{runErr}");
            Assert.Contains("ExternalConsumer NuGet NativeAOT OK", runOut, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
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
