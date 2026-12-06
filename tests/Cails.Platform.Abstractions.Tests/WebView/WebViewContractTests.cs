using System.Text;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Xunit;

namespace Cails.Platform.Abstractions.Tests.WebView;

public sealed class WebViewContractTests
{
    [Fact]
    public async Task WebViewContractSupportsAssetInterceptionDevToolsAndUrlNavigation()
    {
        await using var host = new MockPlatformHost();
        var window = await host.Dispatcher.InvokeAsync(
            () => (MockWindowHandle)host.CreateWindow("w1", new WindowOptions(EnableDevTools: true)));

        var webView = window.MockWebView;
        webView.AssetRequestReceived += (_, e) =>
        {
            e.ResponseProvider = _ => ValueTask.FromResult(
                new WebViewAssetResponse(
                    StatusCode: 200,
                    ContentType: "text/html; charset=utf-8",
                    Body: Encoding.UTF8.GetBytes("<h1>Cails</h1>")));
        };

        var response = await webView.SimulateAssetFetchAsync(
            new WebViewAssetRequest("GET", new Uri("cails://app/index.html"), new Dictionary<string, string>()));
        Assert.Equal(200, response.StatusCode);
        Assert.Equal("<h1>Cails</h1>", Encoding.UTF8.GetString(response.Body.Span));

        await host.Dispatcher.InvokeAsync(() =>
        {
            webView.Navigate(new Uri("http://localhost:5173/"));
            webView.AddDocumentStartScript("window.__cails = true;");
            webView.OpenDevTools();
        });

        Assert.Equal(new Uri("http://localhost:5173/"), webView.CurrentUri);
        Assert.Single(webView.DocumentStartScripts);
        Assert.Equal(1, webView.DevToolsOpenCount);
    }
}
