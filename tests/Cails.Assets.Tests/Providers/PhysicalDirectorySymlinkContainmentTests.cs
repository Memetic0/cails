using System.Text;
using Cails.Assets.Providers;
using Xunit;

namespace Cails.Assets.Tests.Providers;

public sealed class PhysicalDirectorySymlinkContainmentTests
{
    [Fact]
    public async Task SymlinkEscapingAssetRootIsRejectedWhileInRootFileIsServed()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), $"cails-symlink-test-{Guid.NewGuid():N}");
        var rootDir = Path.Combine(baseDir, "wwwroot");
        var outsideDir = Path.Combine(baseDir, "secret");
        Directory.CreateDirectory(rootDir);
        Directory.CreateDirectory(outsideDir);

        try
        {
            var insideFile = Path.Combine(rootDir, "ok.txt");
            var secretFile = Path.Combine(outsideDir, "secret.txt");
            await File.WriteAllTextAsync(insideFile, "inside");
            await File.WriteAllTextAsync(secretFile, "top-secret");

            var linkFile = Path.Combine(rootDir, "leak.txt");
            File.CreateSymbolicLink(linkFile, secretFile);

            var linkDir = Path.Combine(rootDir, "linked-dir");
            Directory.CreateSymbolicLink(linkDir, outsideDir);

            var provider = new PhysicalDirectoryAssetProvider(rootDir);

            var ok = await provider.TryGetAsync("/ok.txt");
            Assert.NotNull(ok);
            Assert.Equal("inside", Encoding.UTF8.GetString(ok!.Content.Span));

            Assert.Null(await provider.TryGetAsync("/leak.txt"));
            Assert.Null(await provider.TryGetAsync("/linked-dir/secret.txt"));
        }
        finally
        {
            if (Directory.Exists(baseDir)) { Directory.Delete(baseDir, recursive: true); }
        }
    }
}
