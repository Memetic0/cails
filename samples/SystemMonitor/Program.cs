using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;

var isSmoke = args.Contains("--smoke", StringComparer.Ordinal);
var useMock = isSmoke
    || args.Contains("--headless-mock", StringComparer.Ordinal)
    || string.Equals(Environment.GetEnvironmentVariable("CAILS_HEADLESS_MOCK"), "1", StringComparison.Ordinal);

var builder = CailsApp.CreateBuilder(args);
builder.Options.ApplicationName = "SystemMonitor";
builder.Options.ApplicationId = "com.cails.samples.system_monitor";
builder.UseDefaultPlatform(forceHeadlessMock: useMock);
builder.Services.AddCailsBridge();
builder.AddGeneratedServices();

await using var app = builder.Build();
_ = app.Services.GetRequiredService<IBridgeHost>();

if (isSmoke)
{
    var pipeline = app.Services.GetRequiredService<IAssetPipeline>();
    var htmlRes = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/index.html"), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
    if (htmlRes.StatusCode != 200 || htmlRes.Body.Length == 0)
    {
        Console.Error.WriteLine($"SystemMonitor smoke failed: /index.html returned {htmlRes.StatusCode}.");
        return 1;
    }

    var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("SystemMonitor", InitialUri: new Uri("cails://app/")));
    var req = new ProtoWriter(16);
    req.WriteInt32Field(1, 10);
    req.WriteInt32Field(2, 3);
    var streamCall = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateStreamCall("s-1", "/TelemetryService/StreamMetricsAsync", req.ToArray()));
    await win.MockWebView.SimulateJsMessageAsync(streamCall, new Uri("cails://app/"));

    var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
    var dataChunks = 0;
    var gotTrailers = false;
    while (!gotTrailers && DateTimeOffset.UtcNow < deadline)
    {
        var messages = win.MockWebView.SentMessagesToJs;
        dataChunks = 0;
        gotTrailers = false;
        foreach (var wire in messages)
        {
            var env = GrpcEnvelopeCodec.Deserialize(wire);
            if (env.Kind == GrpcWireKind.StreamData) { dataChunks++; }
            else if (env.Kind == GrpcWireKind.Trailers && env.Error is null) { gotTrailers = true; }
        }

        if (!gotTrailers) { await Task.Delay(10); }
    }

    if (!gotTrailers || dataChunks != 3)
    {
        Console.Error.WriteLine($"SystemMonitor smoke failed: expected 3 stream frames + Ok trailers, got chunks={dataChunks}, trailers={gotTrailers}.");
        return 1;
    }

    var embedded = app.Services.GetRequiredService<IAssetProvider>() is EmbeddedAssetProvider;
    Console.WriteLine($"SystemMonitor smoke OK (streamFrames={dataChunks}, embeddedAssets={embedded}, indexBytes={htmlRes.Body.Length})");
    return 0;
}

app.OnReady(async ct =>
{
    await app.Windows.CreateMainAsync(
        new WindowOptions("SystemMonitor", Width: 960, Height: 640, InitialUri: app.Options.ResolveInitialUri()), ct: ct);
});

using var shutdownCts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; shutdownCts.Cancel(); app.Quit(0); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => { shutdownCts.Cancel(); app.Quit(0); };

return await app.RunAsync(shutdownCts.Token);
