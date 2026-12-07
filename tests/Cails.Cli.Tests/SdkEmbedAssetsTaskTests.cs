using System.IO.Compression;
using System.Text;
using Cails.Sdk.Tasks;
using Xunit;

namespace Cails.Cli.Tests;

public sealed class SdkEmbedAssetsTaskTests
{
    [Fact]
    public void EmbedAssetsTaskCompressesIncrementallyAndGeneratesFrozenDictionarySource()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"cails-embed-test-{Guid.NewGuid():N}");
        try
        {
            var distDir = Path.Combine(tempDir, "dist");
            var assetsSubDir = Path.Combine(distDir, "assets");
            var objDir = Path.Combine(tempDir, "obj", "cails-assets");
            var generatedCs = Path.Combine(tempDir, "obj", "CailsEmbeddedAssets.g.cs");
            Directory.CreateDirectory(assetsSubDir);

            var indexHtml = Path.Combine(distDir, "index.html");
            var appJs = Path.Combine(assetsSubDir, "index-a1b2c3d4.js");
            var iconPng = Path.Combine(assetsSubDir, "logo.png");
            var bigBin = Path.Combine(assetsSubDir, "payload-256k.bin");

            File.WriteAllText(indexHtml, string.Concat(Enumerable.Repeat("<div class=\"cails\">Hello Cails Single Binary</div>\n", 40)));
            File.WriteAllText(appJs, string.Concat(Enumerable.Repeat("export const answer = 42; console.log('cails');\n", 40)));
            File.WriteAllBytes(iconPng, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03]);
            var randomBytes = new byte[256 * 1024];
            new Random(42).NextBytes(randomBytes);
            File.WriteAllBytes(bigBin, randomBytes);

            var task1 = new CailsEmbedAssetsTask
            {
                AssetsDirectory = distDir,
                IntermediateDirectory = objDir,
                GeneratedSourcePath = generatedCs,
            };

            Assert.True(task1.Execute());
            Assert.Equal(4, task1.RecompressedCount);
            Assert.Equal(0, task1.ReusedCount);
            Assert.Equal(4, task1.EmbeddedResources.Length);
            Assert.True(File.Exists(generatedCs));

            var source = File.ReadAllText(generatedCs);
            Assert.True(new FileInfo(generatedCs).Length < 4096, $"Generated .g.cs must stay compact (< 4 KB) without raw byte arrays, got {new FileInfo(generatedCs).Length} bytes.");
            Assert.DoesNotContain("ReadOnlySpan<byte> Asset_", source, StringComparison.Ordinal);
            Assert.Contains("FrozenDictionary<string, EmbeddedAssetInfo>", source, StringComparison.Ordinal);
            Assert.Contains("\"/index.html\"", source, StringComparison.Ordinal);
            Assert.Contains("\"/assets/index-a1b2c3d4.js\"", source, StringComparison.Ordinal);
            Assert.Contains("\"/assets/logo.png\"", source, StringComparison.Ordinal);
            Assert.Contains("\"/assets/payload-256k.bin\"", source, StringComparison.Ordinal);
            Assert.Contains("[ModuleInitializer]", source, StringComparison.Ordinal);
            Assert.Contains("EmbeddedAssetRegistry.Register(CreateProvider)", source, StringComparison.Ordinal);

            // Verify Brotli resource decompresses cleanly back to original index.html
            var htmlResource = task1.EmbeddedResources.Single(r => r.GetMetadata("LogicalName").Contains("index.html", StringComparison.Ordinal));
            Assert.EndsWith(".br", htmlResource.ItemSpec, StringComparison.Ordinal);
            using (var fs = File.OpenRead(htmlResource.ItemSpec))
            using (var br = new BrotliStream(fs, CompressionMode.Decompress))
            using (var sr = new StreamReader(br, Encoding.UTF8))
            {
                Assert.Equal(File.ReadAllText(indexHtml), sr.ReadToEnd());
            }

            // Second run with unchanged files must skip recompression (G-P7.T1.S1)
            var firstWriteTime = File.GetLastWriteTimeUtc(generatedCs);
            var task2 = new CailsEmbedAssetsTask
            {
                AssetsDirectory = distDir,
                IntermediateDirectory = objDir,
                GeneratedSourcePath = generatedCs,
            };

            Assert.True(task2.Execute());
            Assert.Equal(0, task2.RecompressedCount);
            Assert.Equal(4, task2.ReusedCount);
            Assert.Equal(4, task2.EmbeddedResources.Length);
            Assert.Equal(firstWriteTime, File.GetLastWriteTimeUtc(generatedCs));

            // Modifying one file must recompress only that file
            File.WriteAllText(indexHtml, string.Concat(Enumerable.Repeat("<main>Updated Cails UI v2</main>\n", 50)));
            var task3 = new CailsEmbedAssetsTask
            {
                AssetsDirectory = distDir,
                IntermediateDirectory = objDir,
                GeneratedSourcePath = generatedCs,
            };

            Assert.True(task3.Execute());
            Assert.Equal(1, task3.RecompressedCount);
            Assert.Equal(3, task3.ReusedCount);
        }
        finally
        {
            if (Directory.Exists(tempDir)) { Directory.Delete(tempDir, recursive: true); }
        }
    }
}
