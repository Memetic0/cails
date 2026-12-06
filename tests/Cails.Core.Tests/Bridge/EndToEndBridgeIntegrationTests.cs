using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Core.Bridge.Bootstrap;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Serialization;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Bridge;

public sealed class EndToEndBridgeIntegrationTests
{
    [Fact]
    public void EmbeddedRuntimeBootstrapScriptIsPresentAndUnder6KbGzipped()
    {
        var script = RuntimeBootstrapScript.GetSource();
        Assert.False(string.IsNullOrWhiteSpace(script));

        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            gz.Write(Encoding.UTF8.GetBytes(script));
        }

        Assert.True(ms.Length <= 6144, $"Expected <= 6144 gzipped bytes, got {ms.Length}.");
    }

    [Fact]
    public async Task FullInMemoryBridgeServesAssetsInjectsBootstrapAndExecutesRpcOverMockWebView()
    {
        var assets = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/index.html"] = new(Encoding.UTF8.GetBytes("<!doctype html><html><body>Cails Ready</body></html>")),
        });

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge(assets);
        await using var app = builder.Build();

        _ = app.Services.GetRequiredService<IBridgeHost>();
        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("GreetService", "Greet", (args, _) =>
        {
            var name = args[0].GetString()!;
            return ValueTask.FromResult(JsonSerializer.SerializeToElement($"Hello, {name}!", CailsProtocolJsonContext.Default.String));
        }));

        var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("E2E"));

        // Verify DocumentStart bootstrap script was automatically injected.
        await app.Dispatcher.InvokeAsync(() => { });
        Assert.Single(win.MockWebView.DocumentStartScripts);
        Assert.Equal(RuntimeBootstrapScript.GetSource(), win.MockWebView.DocumentStartScripts[0]);

        // Verify in-memory custom scheme asset fetch.
        var assetResponse = await win.MockWebView.SimulateAssetFetchAsync(
            new WebViewAssetRequest("GET", new Uri("cails://app/"), new Dictionary<string, string>()));
        Assert.Equal(200, assetResponse.StatusCode);
        Assert.Contains("Cails Ready", Encoding.UTF8.GetString(assetResponse.Body.Span), StringComparison.Ordinal);

        // Verify untrusted origin message is dropped before RPC dispatch.
        var badCall = WireFrameCodec.Serialize(WireFramePayload.CreateCall("bad", "GreetService", "Greet", JsonDocument.Parse("""["Evil"]""").RootElement));
        await win.MockWebView.SimulateJsMessageAsync(badCall, new Uri("https://evil.example/"));
        await Task.Delay(30);
        Assert.Empty(win.MockWebView.SentMessagesToJs);

        // Verify trusted origin RPC succeeds over in-memory bridge.
        var goodCall = WireFrameCodec.Serialize(WireFramePayload.CreateCall("good", "GreetService", "Greet", JsonDocument.Parse("""["Ada"]""").RootElement));
        await win.MockWebView.SimulateJsMessageAsync(goodCall, new Uri("cails://app/"));

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(3);
        while (win.MockWebView.SentMessagesToJs.Count == 0 && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        var reply = WireFrameCodec.Deserialize(win.MockWebView.SentMessagesToJs.Single());
        Assert.Equal(WireFrameKind.Reply, reply.Kind);
        Assert.Equal("good", reply.Id);
        Assert.Equal("Hello, Ada!", reply.Data!.Value.GetString());
    }
}
