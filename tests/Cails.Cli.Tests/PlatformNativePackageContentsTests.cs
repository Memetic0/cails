using System.IO.Compression;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

[Collection("DotNetBuildSerial")]
public sealed class PlatformNativePackageContentsTests
{
    [Fact]
    public async Task LinuxPlatformNupkgIncludesNativeSharedLibraryStaticArchiveAndTransitiveTargets()
    {
        if (!OperatingSystem.IsLinux()) { return; }

        var tempDir = CliTestHarness.CreateTempDir("cails-linux-nupkg");
        try
        {
            var repoRoot = CliTestHarness.FindRepoRoot();
            var linuxProj = Path.Combine(repoRoot, "src", "Cails.Platform.Linux", "Cails.Platform.Linux.csproj");
            var (rc, stdOut, stdErr) = await CliTestHarness.RunProcessAsync(
                "dotnet",
                $"pack \"{linuxProj}\" -c Release --no-build -p:PackageVersion=0.3.99-test -p:Version=0.3.99-test -o \"{tempDir}\"",
                repoRoot,
                new Dictionary<string, string>(StringComparer.Ordinal) { ["HOME"] = tempDir });

            Assert.True(rc == 0, $"dotnet pack failed:\n{stdOut}\n{stdErr}");
            var nupkgPath = Path.Combine(tempDir, "Cails.Platform.Linux.0.3.99-test.nupkg");
            Assert.True(File.Exists(nupkgPath));

            using var archive = ZipFile.OpenRead(nupkgPath);
            var entries = archive.Entries.Select(e => e.FullName).ToHashSet(StringComparer.Ordinal);
            Assert.Contains(entries, e => e.StartsWith("runtimes/linux-", StringComparison.Ordinal) && e.EndsWith("/native/libcails_linux.so", StringComparison.Ordinal));
            Assert.Contains(entries, e => e.StartsWith("buildTransitive/native/linux-", StringComparison.Ordinal) && e.EndsWith("/libcails_linux.a", StringComparison.Ordinal));
            Assert.Contains("buildTransitive/Cails.Platform.Linux.targets", entries);
            Assert.Contains("build/Cails.Platform.Linux.targets", entries);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempDir);
        }
    }
}
