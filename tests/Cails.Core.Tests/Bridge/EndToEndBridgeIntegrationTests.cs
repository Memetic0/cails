using System.IO.Compression;
using System.Text;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Core.Bridge.Bootstrap;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Desktop;
using Cails.Core.Hosting;
using Cails.Core.Security.Types;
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
    public async Task FullInMemoryBridgeServesAssetsInjectsBootstrapAndExecutesBinaryGrpcOverMockWebView()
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
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("GreetService", "Greet", (req, _) =>
        {
            var name = DesktopProtoCodecs.DecodeString(req.Span);
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeString($"Hello, {name}!"));
        }));

        var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("E2E"));

        await app.Dispatcher.InvokeAsync(() => { });
        Assert.Single(win.MockWebView.DocumentStartScripts);
        var expectedBootstrap = RuntimeBootstrapScript.GetSource(app.Services.GetRequiredService<CailsSecurityOptions>().AllowedMessageOrigins);
        Assert.Equal(expectedBootstrap, win.MockWebView.DocumentStartScripts[0]);

        var assetResponse = await win.MockWebView.SimulateAssetFetchAsync(
            new WebViewAssetRequest("GET", new Uri("cails://app/"), new Dictionary<string, string>()));
        Assert.Equal(200, assetResponse.StatusCode);
        Assert.Contains("Cails Ready", Encoding.UTF8.GetString(assetResponse.Body.Span), StringComparison.Ordinal);

        // Untrusted origin message is dropped before gRPC dispatch.
        var badCall = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("bad", "/GreetService/Greet", DesktopProtoCodecs.EncodeString("Evil")));
        await win.MockWebView.SimulateJsMessageAsync(badCall, new Uri("https://evil.example/"));
        await Task.Delay(30);
        Assert.Empty(win.MockWebView.SentMessagesToJs);

        // Trusted origin binary gRPC call succeeds over in-memory bridge.
        var goodCall = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("good", "/GreetService/Greet", DesktopProtoCodecs.EncodeString("Ada")));
        await win.MockWebView.SimulateJsMessageAsync(goodCall, new Uri("cails://app/"));

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(3);
        while (win.MockWebView.SentMessagesToJs.Count == 0 && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        var reply = GrpcEnvelopeCodec.Deserialize(win.MockWebView.SentMessagesToJs.Single());
        Assert.Equal(GrpcWireKind.UnaryReply, reply.Kind);
        Assert.Equal("good", reply.Id);
        Assert.Equal("Hello, Ada!", DesktopProtoCodecs.DecodeString(reply.UnpackMessageBytes().Span));
    }
}
