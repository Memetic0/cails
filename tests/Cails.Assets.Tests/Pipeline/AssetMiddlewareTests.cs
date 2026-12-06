using System.Text;
using Cails.Assets.Middleware;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Xunit;

namespace Cails.Assets.Tests.Pipeline;

public sealed class AssetMiddlewareTests
{
    private sealed class MediaThumbnailMiddleware : IAssetMiddleware
    {
        public ValueTask<AssetResponse> InvokeAsync(
            AssetRequest request,
            Func<AssetRequest, CancellationToken, ValueTask<AssetResponse>> nextHandler,
            CancellationToken ct = default)
        {
            if (request.Uri.AbsolutePath.StartsWith("/media/", StringComparison.Ordinal))
            {
                return ValueTask.FromResult(new AssetResponse(
                    200,
                    "image/png",
                    Encoding.ASCII.GetBytes("PNG-THUMB"),
                    new Dictionary<string, string> { ["X-Source"] = "custom-middleware" }));
            }

            return nextHandler(request, ct);
        }
    }

    [Fact]
    public async Task CustomMiddlewareInterceptsPrefixAndShortCircuitsEmbeddedLookup()
    {
        var provider = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/index.html"] = new(Encoding.UTF8.GetBytes("<html/>")),
        });

        var pipeline = new AssetPipeline(provider, middlewares: [new MediaThumbnailMiddleware()]);

        var media = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/media/avatar.png"), new Dictionary<string, string>()));
        Assert.Equal(200, media.StatusCode);
        Assert.Equal("image/png", media.ContentType);
        Assert.Equal("custom-middleware", media.Headers["X-Source"]);
        Assert.Equal("PNG-THUMB", Encoding.ASCII.GetString(media.Body.Span));

        var index = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/"), new Dictionary<string, string>()));
        Assert.Equal(200, index.StatusCode);
        Assert.Equal("<html/>", Encoding.UTF8.GetString(index.Body.Span));
    }
}
