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
}
