using System.IO.Compression;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Xunit;

namespace Cails.Assets.Tests.Pipeline;

public sealed class AssetHttpPreDecompressionAndLimitTests
{
    [Fact]
    public async Task ConditionalNotModifiedAndNonRangeHeadSkipBrotliDecompression()
    {
        // Deliberately invalid Brotli bytes: if the pipeline attempted decompression, it would fail or return 413.
        byte[] corruptBrotli = [0xFF, 0xFE, 0xFD, 0xFC];
        var provider = new InMemoryAssetProvider([
            new KeyValuePair<string, AssetEntry>(
                "/bundle.js",
                new AssetEntry(corruptBrotli, "text/javascript; charset=utf-8", "\"v1-etag\"", IsBrotliCompressed: true)),
        ]);
        var pipeline = new AssetPipeline(provider);

        var notModified = await pipeline.HandleAsync(new AssetRequest(
            "GET",
            new Uri("cails://app/bundle.js"),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["If-None-Match"] = "\"v1-etag\"" }));
        Assert.Equal(304, notModified.StatusCode);
        Assert.True(notModified.Body.IsEmpty);

        var headResp = await pipeline.HandleAsync(new AssetRequest(
            "HEAD",
            new Uri("cails://app/bundle.js"),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
        Assert.Equal(200, headResp.StatusCode);
        Assert.True(headResp.Body.IsEmpty);
        Assert.Equal("\"v1-etag\"", headResp.Headers["ETag"]);
    }

    [Fact]
    public async Task OversizedBrotliPayloadReturnsHttp413PayloadTooLarge()
    {
        var raw = new byte[4096];
        Array.Fill(raw, (byte)'A');
        using var ms = new MemoryStream();
        using (var br = new BrotliStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            br.Write(raw, 0, raw.Length);
        }

        var provider = new InMemoryAssetProvider([
            new KeyValuePair<string, AssetEntry>(
                "/bomb.bin",
                new AssetEntry(ms.ToArray(), "application/octet-stream", "\"bomb\"", IsBrotliCompressed: true)),
        ]);
        var pipeline = new AssetPipeline(provider, new AssetPipelineOptions { MaxDecompressedAssetBytes = 1024 });

        var res = await pipeline.HandleAsync(new AssetRequest(
            "GET",
            new Uri("cails://app/bomb.bin"),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
        Assert.Equal(413, res.StatusCode);
    }
}
