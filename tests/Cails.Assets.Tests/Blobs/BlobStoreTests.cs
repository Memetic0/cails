using Cails.Assets.Blobs;
using Cails.Assets.Blobs.Types;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Xunit;

namespace Cails.Assets.Tests.Blobs;

public sealed class BlobStoreTests
{
    private sealed class ManualTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now += delta;
    }

    [Fact]
    public async Task TenMegabyteBinaryTransfersWithoutBase64AndEvictsAfterConsumption()
    {
        var blobStore = new BlobStore(new BlobStoreOptions { MaxTotalBytes = 32L * 1024 * 1024 });
        var pipeline = new AssetPipeline(
            new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()),
            middlewares: [new BlobAssetMiddleware(blobStore)]);

        const int tenMegabytes = 10 * 1024 * 1024;
        var payload = new byte[tenMegabytes];
        for (var i = 0; i < payload.Length; i += 4096)
        {
            payload[i] = (byte)(i % 251);
        }

        var ticket = blobStore.Register(payload, "application/octet-stream", consumeOnce: true);
        Assert.Equal(32, ticket.Token.Length);
        Assert.Equal(tenMegabytes, blobStore.CurrentTotalBytes);

        var firstFetch = await pipeline.HandleAsync(new AssetRequest("GET", new Uri($"cails://app{ticket.Path}"), new Dictionary<string, string>()));
        Assert.Equal(200, firstFetch.StatusCode);
        Assert.Equal(tenMegabytes, firstFetch.Body.Length);
        Assert.True(firstFetch.Body.Span.SequenceEqual(payload));
        Assert.Equal(0, blobStore.CurrentTotalBytes);

        var secondFetch = await pipeline.HandleAsync(new AssetRequest("GET", new Uri($"cails://app{ticket.Path}"), new Dictionary<string, string>()));
        Assert.Equal(404, secondFetch.StatusCode);
    }

    [Fact]
    public void BlobStoreEnforcesTtlExpirationAndMemoryBudget()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 6, 19, 0, 0, TimeSpan.Zero));
        var store = new BlobStore(new BlobStoreOptions { MaxTotalBytes = 1024, DefaultTtl = TimeSpan.FromSeconds(30) }, clock);

        var t1 = store.Register(new byte[700], consumeOnce: false);
        Assert.Throws<InvalidOperationException>(() => store.Register(new byte[500]));

        clock.Advance(TimeSpan.FromSeconds(31));
        Assert.False(store.TryTake(t1.Token, out _));
        Assert.Equal(0, store.CurrentTotalBytes);

        var t2 = store.Register(new byte[500]);
        Assert.Equal(500, store.CurrentTotalBytes);
        Assert.True(store.TryTake(t2.Token, out _));
    }

    [Fact]
    public async Task BlobMiddlewareEnforcesSandboxHeadersMethodGuardsCrossSiteRejectionAndNonConsumingHead()
    {
        using var blobStore = new BlobStore(new BlobStoreOptions { MaxTotalBytes = 1024 * 1024 });
        var pipeline = new AssetPipeline(
            new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()),
            middlewares: [new BlobAssetMiddleware(blobStore)]);

        var ticket = blobStore.Register("<svg onload='alert(1)'/>"u8.ToArray(), "image/svg+xml", consumeOnce: true);
        var uri = new Uri($"cails://app{ticket.Path}");

        // Cross-site request must be rejected with 403 without consuming the blob.
        var crossSite = await pipeline.HandleAsync(new AssetRequest("GET", uri, new Dictionary<string, string> { ["Sec-Fetch-Site"] = "cross-site" }));
        Assert.Equal(403, crossSite.StatusCode);
        Assert.True(blobStore.TryPeek(ticket.Token, out _));

        // OPTIONS/POST must return 405 without consuming the blob.
        var optionsRes = await pipeline.HandleAsync(new AssetRequest("OPTIONS", uri, new Dictionary<string, string>()));
        Assert.Equal(405, optionsRes.StatusCode);
        Assert.True(blobStore.TryPeek(ticket.Token, out _));

        // HEAD must return 200 + empty body + sandbox headers WITHOUT consuming the single-use blob.
        var headRes = await pipeline.HandleAsync(new AssetRequest("HEAD", uri, new Dictionary<string, string>()));
        Assert.Equal(200, headRes.StatusCode);
        Assert.Equal(0, headRes.Body.Length);
        Assert.Contains("sandbox", headRes.Headers["Content-Security-Policy"], StringComparison.Ordinal);
        Assert.Equal("nosniff", headRes.Headers["X-Content-Type-Options"]);
        Assert.Equal("no-store", headRes.Headers["Cache-Control"]);
        Assert.Equal("same-origin", headRes.Headers["Cross-Origin-Resource-Policy"]);
        Assert.True(blobStore.TryPeek(ticket.Token, out _));

        // GET consumes the blob and attaches the same hardening headers.
        var getRes = await pipeline.HandleAsync(new AssetRequest("GET", uri, new Dictionary<string, string>()));
        Assert.Equal(200, getRes.StatusCode);
        Assert.Contains("sandbox", getRes.Headers["Content-Security-Policy"], StringComparison.Ordinal);
        Assert.Equal("nosniff", getRes.Headers["X-Content-Type-Options"]);
        Assert.Equal(0, blobStore.CurrentTotalBytes);
    }

    [Fact]
    public async Task AssetPipelineAppliesCspAndNoSniffToSvgAndXhtmlDocuments()
    {
        var provider = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/icon.svg"] = new AssetEntry("<svg/>"u8.ToArray(), "image/svg+xml", "etag-svg", IsBrotliCompressed: false),
            ["/page.xhtml"] = new AssetEntry("<html/>"u8.ToArray(), "application/xhtml+xml", "etag-xhtml", IsBrotliCompressed: false),
        });
        var pipeline = new AssetPipeline(provider);

        var svg = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/icon.svg"), new Dictionary<string, string>()));
        Assert.Equal(200, svg.StatusCode);
        Assert.True(svg.Headers.ContainsKey("Content-Security-Policy"));
        Assert.Equal("nosniff", svg.Headers["X-Content-Type-Options"]);

        var xhtml = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/page.xhtml"), new Dictionary<string, string>()));
        Assert.Equal(200, xhtml.StatusCode);
        Assert.True(xhtml.Headers.ContainsKey("Content-Security-Policy"));
        Assert.Equal("nosniff", xhtml.Headers["X-Content-Type-Options"]);
    }

    [Fact]
    public async Task BlobStoreBackgroundTimerEvictsExpiredBlobsWithoutSubsequentWrite()
    {
        using var store = new BlobStore(new BlobStoreOptions
        {
            MaxTotalBytes = 1024 * 1024,
            DefaultTtl = TimeSpan.FromMilliseconds(80),
            CleanupInterval = TimeSpan.FromMilliseconds(40),
        });

        _ = store.Register(new byte[256], consumeOnce: false);
        Assert.Equal(256, store.CurrentTotalBytes);

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(3);
        while (store.CurrentTotalBytes > 0 && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(25);
        }

        Assert.Equal(0, store.CurrentTotalBytes);
    }
}
