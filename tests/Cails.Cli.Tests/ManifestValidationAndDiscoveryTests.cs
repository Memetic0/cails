using Cails.Cli.Manifest;
using Cails.Cli.Manifest.Types;
using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

public sealed class ManifestValidationAndDiscoveryTests
{
    [Fact]
    public void AutoDiscoversManifestFromNestedSubdirectoryAndExplicitProjectFlag()
    {
        var dir = CliTestHarness.CreateTempDir("cails-manifest-ok");
        try
        {
            var manifestPath = Path.Combine(dir, "cails.json");
            File.WriteAllText(manifestPath, """
                {
                  "name": "DemoApp",
                  "identifier": "com.example.demoapp",
                  "version": "1.0.0",
                  "backend": { "project": "src/DemoApp/DemoApp.csproj", "aot": true },
                  "frontend": {
                    "dir": "frontend",
                    "packageManager": "pnpm",
                    "installCommand": "pnpm install",
                    "buildCommand": "pnpm run build",
                    "devCommand": "pnpm run dev -- --port {port} --strictPort",
                    "distDir": "frontend/dist",
                    "bindingsOutDir": "frontend/src/bindings"
                  }
                }
                """);

            var nested = Path.Combine(dir, "frontend", "src", "components");
            Directory.CreateDirectory(nested);

            var fromNested = ManifestLocator.Load(nested);
            Assert.True(fromNested.IsValid, string.Join("; ", fromNested.Errors));
            Assert.Equal("DemoApp", fromNested.Manifest!.Name);
            Assert.Equal(manifestPath, fromNested.ManifestPath);

            var fromFlag = ManifestLocator.Load(Path.GetTempPath(), manifestPath);
            Assert.True(fromFlag.IsValid);
            Assert.Equal("com.example.demoapp", fromFlag.Manifest!.Identifier);
            Assert.Equal("https://cails.e2e.one/schemas/cails.v1.json", CailsProjectManifest.SchemaUrl);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(dir);
        }
    }

    [Fact]
    public async Task InvalidJsonAndSchemaErrorsPrintFilePathAndPropertyPathAndExitNonZero()
    {
        var dir = CliTestHarness.CreateTempDir("cails-manifest-bad");
        try
        {
            var malformedPath = Path.Combine(dir, "cails.json");
            File.WriteAllText(malformedPath, "{ \"name\": \"Broken\", ");

            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            var rcMalformed = await app.RunAsync(["generate", "bindings", "--project", malformedPath], stdout, stderr);
            Assert.NotEqual(0, rcMalformed);
            Assert.Contains(malformedPath, stderr.ToString(), StringComparison.Ordinal);
            Assert.Contains("line", stderr.ToString(), StringComparison.OrdinalIgnoreCase);

            File.WriteAllText(malformedPath, """
                {
                  "name": "",
                  "identifier": "not-reverse-dns",
                  "version": "1.0.0",
                  "backend": { "project": "src/App/App.txt" },
                  "frontend": {
                    "dir": "frontend",
                    "packageManager": "cargo",
                    "buildCommand": "build",
                    "devCommand": "dev",
                    "distDir": "dist",
                    "bindingsOutDir": "bindings"
                  }
                }
                """);

            stderr = new StringWriter();
            var rcSchema = await app.RunAsync(["generate", "bindings", "--project", malformedPath], stdout, stderr);
            Assert.NotEqual(0, rcSchema);
            var errText = stderr.ToString();
            Assert.Contains(malformedPath, errText, StringComparison.Ordinal);
            Assert.Contains("$.name", errText, StringComparison.Ordinal);
            Assert.Contains("$.identifier", errText, StringComparison.Ordinal);
            Assert.Contains("$.backend.project", errText, StringComparison.Ordinal);
            Assert.Contains("$.frontend.packageManager", errText, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(dir);
        }
    }

    [Fact]
    public void ManifestValidatorRejectsEscapingRootedAndOverlappingPaths()
    {
        var dir = CliTestHarness.CreateTempDir("cails-manifest-paths");
        try
        {
            var manifestPath = Path.Combine(dir, "cails.json");

            var escaping = new CailsProjectManifest
            {
                Name = "PathTest",
                Identifier = "com.example.pathtest",
                Version = "1.0.0",
                Backend = new BackendManifestInfo { Project = "../../outside/App.csproj" },
                Frontend = new FrontendManifestInfo
                {
                    Dir = "../outside",
                    PackageManager = "pnpm",
                    BuildCommand = "pnpm build",
                    DevCommand = "pnpm dev",
                    DistDir = "/tmp/evil-dist",
                    BindingsOutDir = "../outside/bindings",
                },
            };

            var res1 = ManifestValidator.Validate(manifestPath, escaping);
            Assert.False(res1.IsValid);
            Assert.Contains(res1.Errors, e => e.Contains("$.backend.project", StringComparison.Ordinal));
            Assert.Contains(res1.Errors, e => e.Contains("$.frontend.dir", StringComparison.Ordinal));
            Assert.Contains(res1.Errors, e => e.Contains("$.frontend.distDir", StringComparison.Ordinal));
            Assert.Contains(res1.Errors, e => e.Contains("$.frontend.bindingsOutDir", StringComparison.Ordinal));

            var overlapping = new CailsProjectManifest
            {
                Name = "PathTest",
                Identifier = "com.example.pathtest",
                Version = "1.0.0",
                Backend = new BackendManifestInfo { Project = "src/App.csproj" },
                Frontend = new FrontendManifestInfo
                {
                    Dir = "frontend",
                    PackageManager = "pnpm",
                    BuildCommand = "pnpm build",
                    DevCommand = "pnpm dev",
                    DistDir = "frontend/dist",
                    BindingsOutDir = "frontend",
                },
            };

            var res2 = ManifestValidator.Validate(manifestPath, overlapping);
            Assert.False(res2.IsValid);
            Assert.Contains(res2.Errors, e => e.Contains("$.frontend.bindingsOutDir", StringComparison.Ordinal));
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(dir);
        }
    }

    [Theory]
    [InlineData("MarkdownNotes")]
    [InlineData("SystemMonitor")]
    public void ShowcaseSampleManifestsPassValidation(string sampleName)
    {
        var sampleDir = Path.Combine(CliTestHarness.FindRepoRoot(), "samples", sampleName);
        var loaded = ManifestLocator.Load(sampleDir);
        Assert.True(loaded.IsValid, $"Sample '{sampleName}' manifest failed validation: {string.Join("; ", loaded.Errors)}");
        Assert.Equal(sampleName, loaded.Manifest!.Name);
    }
}
