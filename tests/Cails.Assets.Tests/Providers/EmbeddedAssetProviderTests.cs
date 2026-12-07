using System.Collections.Frozen;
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
        var manifest = new Dictionary<string, EmbeddedAssetInfo>(StringComparer.Ordinal)
        {
            ["/missing.html"] = new("nonexistent.resource.name", "text/html; charset=utf-8", "\"none\"", false),
            ["/self.cs"] = new("cails.test.self.cs", "text/plain; charset=utf-8", "\"self-etag\"", false),
            ["/index.html"] = new("cails.test.index.html.br", "text/html; charset=utf-8", "\"abc123\"", true),
        }.ToFrozenDictionary(StringComparer.Ordinal);

        var provider = new EmbeddedAssetProvider(typeof(EmbeddedAssetProviderTests).Assembly, manifest);
        Assert.Equal(3, provider.Count);
        Assert.Contains("/missing.html", provider.Routes);
        Assert.Contains("/self.cs", provider.Routes);
        Assert.Contains("/index.html", provider.Routes);
        Assert.Null(await provider.TryGetAsync("/missing.html"));
        Assert.Null(await provider.TryGetAsync("/unknown.js"));

        var loaded = await provider.TryGetAsync("/self.cs");
        Assert.NotNull(loaded);
        Assert.Contains("EmbeddedAssetProviderServesManifestResourceAndCachesBytes", Encoding.UTF8.GetString(loaded!.Content.Span), StringComparison.Ordinal);
        var loadedAgain = await provider.TryGetAsync("/self.cs");
        Assert.Same(loaded, loadedAgain);

        // Serve the real embedded Brotli manifest resource directly through AssetPipeline.
        var pipeline = new AssetPipeline(provider, new AssetPipelineOptions());
        var res = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/index.html"), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
        Assert.Equal(200, res.StatusCode);
        Assert.Equal(html, Encoding.UTF8.GetString(res.Body.Span));
        Assert.True(res.Headers.ContainsKey("Content-Security-Policy"));
        Assert.Equal("\"abc123\"", res.Headers["ETag"]);

        var notModified = await pipeline.HandleAsync(new AssetRequest(
            "GET",
            new Uri("cails://app/index.html"),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["If-None-Match"] = "\"abc123\"" }));
        Assert.Equal(304, notModified.StatusCode);
        Assert.True(notModified.Body.IsEmpty);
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
