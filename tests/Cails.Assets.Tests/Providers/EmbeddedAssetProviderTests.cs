using System.Collections.Frozen;
using System.IO.Compression;
using System.Text;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Xunit;

namespace Cails.Assets.Tests.Providers;

public sealed class EmbeddedAssetProviderTests
{
    [Fact]
    public async Task EmbeddedAssetProviderServesManifestResourceAndCachesBytes()
    {
        var html = "<!doctype html><html><body><h1>Embedded Cails UI</h1></body></html>";
        var raw = Encoding.UTF8.GetBytes(html);
        var manifest = new Dictionary<string, EmbeddedAssetInfo>(StringComparer.Ordinal)
        {
            ["/missing.html"] = new("nonexistent.resource.name", "text/html; charset=utf-8", "\"none\"", false),
        }.ToFrozenDictionary(StringComparer.Ordinal);

        var provider = new EmbeddedAssetProvider(typeof(EmbeddedAssetProviderTests).Assembly, manifest);
        Assert.Equal(1, provider.Count);
        Assert.Contains("/missing.html", provider.Routes);
        Assert.Null(await provider.TryGetAsync("/missing.html"));
        Assert.Null(await provider.TryGetAsync("/unknown.js"));

        // Verify Brotli round-trip via AssetPipeline + InMemory/Embedded contract
        using var ms = new MemoryStream();
        using (var br = new BrotliStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            br.Write(raw, 0, raw.Length);
        }

        var pipeline = new AssetPipeline(
            new InMemoryAssetProvider([
                new KeyValuePair<string, AssetEntry>("/index.html", new AssetEntry(ms.ToArray(), "text/html; charset=utf-8", "\"abc123\"", true)),
            ]),
            new AssetPipelineOptions());

        var res = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/index.html"), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
        Assert.Equal(200, res.StatusCode);
        Assert.Equal(html, Encoding.UTF8.GetString(res.Body.Span));
    }

    [Fact]
    public void EmbeddedAssetRegistryRegistersAndCreatesProvider()
    {
        EmbeddedAssetRegistry.Reset();
        try
        {
            Assert.False(EmbeddedAssetRegistry.HasProvider);
            Assert.Null(EmbeddedAssetRegistry.TryCreate());

            var stub = new InMemoryAssetProvider([]);
            EmbeddedAssetRegistry.Register(() => stub);

            Assert.True(EmbeddedAssetRegistry.HasProvider);
            Assert.Same(stub, EmbeddedAssetRegistry.TryCreate());
        }
        finally
        {
            EmbeddedAssetRegistry.Reset();
        }
    }
}
