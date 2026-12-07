using Cails.Cli.Manifest;
using Cails.Cli.Parsing;
using Cails.Cli.Scaffolding;
using Cails.Cli.Scaffolding.Types;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

public sealed class PackageManagerMatrixTests
{
    [Theory]
    [InlineData("npm", "react-ts", "npm install", "npm run build", "npm run dev -- --port {port} --strictPort", ".npmrc")]
    [InlineData("pnpm", "vue-ts", "pnpm install", "pnpm run build", "pnpm run dev -- --port {port} --strictPort", ".npmrc")]
    [InlineData("bun", "svelte-ts", "bun install", "bun run build", "bun run dev --port {port} --strictPort", "bunfig.toml")]
    [InlineData("yarn", "solid-ts", "yarn install", "yarn build", "yarn dev --port {port} --strictPort", ".yarnrc.yml")]
    [InlineData("npm", "angular-ts", "npm install", "npm run build", "npm run start -- --port {port} --host 127.0.0.1", ".npmrc")]
    [InlineData("pnpm", "angular-ts", "pnpm install", "pnpm run build", "pnpm run start -- --port {port} --host 127.0.0.1", ".npmrc")]
    [InlineData("bun", "angular-ts", "bun install", "bun run build", "bun run start --port {port} --host 127.0.0.1", "bunfig.toml")]
    [InlineData("yarn", "angular-ts", "yarn install", "yarn build", "yarn start --port {port} --host 127.0.0.1", ".yarnrc.yml")]
    public async Task PackageManagerMatrixGeneratesValidManifestCommandsAndConfigFiles(
        string pm, string template, string expectedInstall, string expectedBuild, string expectedDev, string expectedConfigFile)
    {
        var tempRoot = CliTestHarness.CreateTempDir($"cails-pm-{pm}-{template}");
        try
        {
            var app = new CliApplication();
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var rc = await app.RunAsync(["init", "PmMatrixApp", "-t", template, "--pm", pm, "-o", tempRoot], stdout, stderr);
            Assert.True(rc == 0, $"init failed: {stderr}");

            var loaded = ManifestLocator.Load(tempRoot);
            Assert.True(loaded.IsValid, string.Join("; ", loaded.Errors));
            var fe = loaded.Manifest!.Frontend!;
            Assert.Equal(pm, fe.PackageManager);
            Assert.Equal(template, fe.Template);
            Assert.Equal(expectedInstall, fe.InstallCommand);
            Assert.Equal(expectedBuild, fe.BuildCommand);
            Assert.Equal(expectedDev, fe.DevCommand);
            Assert.True(File.Exists(Path.Combine(tempRoot, "frontend", expectedConfigFile)));

            Assert.True(PackageManagerProfile.TryParseKind(pm, out var pmKind));
            Assert.True(PackageManagerProfile.TryParseTemplate(template, out var tmplKind));
            var profile = PackageManagerProfile.For(pmKind, tmplKind);
            Assert.False(string.IsNullOrWhiteSpace(profile.ExpectedLockfile));
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }
}
