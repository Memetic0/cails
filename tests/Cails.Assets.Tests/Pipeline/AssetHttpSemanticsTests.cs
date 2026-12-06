using System.Text;
using Cails.Assets.Http;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Xunit;

namespace Cails.Assets.Tests.Pipeline;

public sealed class AssetHttpSemanticsTests
{
    [Fact]
    public async Task MatchingIfNoneMatchETagReturns304NotModified()
    {
        var body = Encoding.UTF8.GetBytes("body { color: #fff; }");
        var provider = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/app.css"] = new(body),
        });
        var pipeline = new AssetPipeline(provider);

        var first = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/app.css"), new Dictionary<string, string>()));
        Assert.Equal(200, first.StatusCode);
        var etag = first.Headers["ETag"];

        var second = await pipeline.HandleAsync(new AssetRequest(
            "GET",
            new Uri("cails://app/app.css"),
            new Dictionary<string, string> { ["If-None-Match"] = etag }));

        Assert.Equal(304, second.StatusCode);
        Assert.Equal(0, second.Body.Length);
    }

    [Fact]
    public async Task RangeHeaderReturns206PartialContentAndInvalidRangeReturns416()
    {
        var content = Encoding.ASCII.GetBytes("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ");
        var provider = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/video.mp4"] = new(content),
        });
        var pipeline = new AssetPipeline(provider);

        var partial = await pipeline.HandleAsync(new AssetRequest(
            "GET",
            new Uri("cails://app/video.mp4"),
            new Dictionary<string, string> { ["Range"] = "bytes=10-19" }));

        Assert.Equal(206, partial.StatusCode);
        Assert.Equal("bytes 10-19/36", partial.Headers["Content-Range"]);
        Assert.Equal("ABCDEFGHIJ", Encoding.ASCII.GetString(partial.Body.Span));

        var invalid = await pipeline.HandleAsync(new AssetRequest(
            "GET",
            new Uri("cails://app/video.mp4"),
            new Dictionary<string, string> { ["Range"] = "bytes=100-200" }));
        Assert.Equal(416, invalid.StatusCode);
    }

    [Fact]
    public async Task BrotliCompressedAssetsDecompressTransparently()
    {
        var original = "Hello Cails Brotli Embedded Asset! " + new string('A', 4096);
        var compressed = BrotliAssetDecoder.Compress(Encoding.UTF8.GetBytes(original));
        Assert.True(compressed.Length < original.Length / 4);

        var provider = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/bundle.js"] = new(compressed, IsBrotliCompressed: true),
        });
        var pipeline = new AssetPipeline(provider);

        var res = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/bundle.js"), new Dictionary<string, string>()));
        Assert.Equal(200, res.StatusCode);
        Assert.Equal("text/javascript; charset=utf-8", res.ContentType);
        Assert.Equal(original, Encoding.UTF8.GetString(res.Body.Span));
    }
}
