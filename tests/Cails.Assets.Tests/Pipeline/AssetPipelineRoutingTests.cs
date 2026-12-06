using System.Text;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Xunit;

namespace Cails.Assets.Tests.Pipeline;

public sealed class AssetPipelineRoutingTests
{
    private static AssetPipeline CreatePipeline(bool isDev = false)
    {
        var provider = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/index.html"] = new(Encoding.UTF8.GetBytes("<html>SPA Root</html>")),
            ["/app.js"] = new(Encoding.UTF8.GetBytes("console.log('ok');")),
            ["/docs/index.html"] = new(Encoding.UTF8.GetBytes("<html>Docs</html>")),
        });

        return new AssetPipeline(provider, new AssetPipelineOptions { IsDevelopment = isDev });
    }

    [Theory]
    [InlineData("cails://app/%2e%2e/etc/passwd")]
    [InlineData("cails://app/docs/../../etc/shadow")]
    [InlineData("cails://app/..%5cwindows%5csystem32")]
    public async Task PathTraversalPayloadsReturnForbidden(string rawUri)
    {
        var pipeline = CreatePipeline();
        var req = new AssetRequest("GET", new Uri(rawUri), new Dictionary<string, string>());

        var res = await pipeline.HandleAsync(req);

        Assert.Equal(403, res.StatusCode);
    }

    [Fact]
    public async Task MissingStaticAssetReturns404WhileExtensionlessRouteFallsBackToSpaIndex()
    {
        var pipeline = CreatePipeline();

        var missingJs = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/missing.js"), new Dictionary<string, string>()));
        Assert.Equal(404, missingJs.StatusCode);

        var spaRoute = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/settings/profile"), new Dictionary<string, string>()));
        Assert.Equal(200, spaRoute.StatusCode);
        Assert.Equal("text/html; charset=utf-8", spaRoute.ContentType);
        Assert.Equal("<html>SPA Root</html>", Encoding.UTF8.GetString(spaRoute.Body.Span));

        var nestedDocs = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/docs/"), new Dictionary<string, string>()));
        Assert.Equal(200, nestedDocs.StatusCode);
        Assert.Equal("<html>Docs</html>", Encoding.UTF8.GetString(nestedDocs.Body.Span));
    }

    [Fact]
    public async Task HtmlResponsesIncludeStrictCspInProductionAndRelaxedCspInDev()
    {
        var prod = CreatePipeline(isDev: false);
        var prodRes = await prod.HandleAsync(new AssetRequest("GET", new Uri("cails://app/"), new Dictionary<string, string>()));
        Assert.True(prodRes.Headers.TryGetValue("Content-Security-Policy", out var prodCsp));
        Assert.Contains("script-src 'self'", prodCsp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", prodCsp, StringComparison.Ordinal);

        var dev = CreatePipeline(isDev: true);
        var devRes = await dev.HandleAsync(new AssetRequest("GET", new Uri("cails://app/"), new Dictionary<string, string>()));
        Assert.True(devRes.Headers.TryGetValue("Content-Security-Policy", out var devCsp));
        Assert.Contains("ws://localhost:*", devCsp, StringComparison.Ordinal);
    }
}
