using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;

var isSmoke = args.Contains("--smoke", StringComparer.Ordinal);
var builder = CailsApp.CreateBuilder(args);
builder.Options.ApplicationName = "MarkdownNotes";
builder.Options.ApplicationId = "com.cails.samples.markdown_notes";

var mockHost = new MockPlatformHost();
builder.UsePlatform(mockHost);
builder.Services.AddCailsBridge();
builder.AddGeneratedServices();

await using var app = builder.Build();
_ = app.Services.GetRequiredService<IBridgeHost>();

using var tray = await app.Dispatcher.InvokeAsync(
    () => app.Tray.Create(new TrayOptions("Cails Markdown Notes", new byte[] { 0x89, 0x50, 0x4E, 0x47 })));

if (isSmoke)
{
    var pipeline = app.Services.GetRequiredService<IAssetPipeline>();
    var htmlRes = await pipeline.HandleAsync(new AssetRequest("GET", new Uri("cails://app/index.html"), new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
    if (htmlRes.StatusCode != 200 || htmlRes.Body.Length == 0)
    {
        Console.Error.WriteLine($"MarkdownNotes smoke failed: /index.html returned {htmlRes.StatusCode}.");
        return 1;
    }

    var mainWin = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("MarkdownNotes", InitialUri: new Uri("cails://app/")));

    // Save note via binary Protobuf gRPC + trigger Mediator notification
    var saveReq = new ProtoWriter(64);
    saveReq.WriteStringField(1, "smoke-note");
    saveReq.WriteStringField(2, "Smoke Title");
    saveReq.WriteStringField(3, "# Hello from Cails Showcase");
    var saveCall = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("n-1", "/NotesService/SaveNoteAsync", saveReq.ToArray()));
    await mainWin.MockWebView.SimulateJsMessageAsync(saveCall, new Uri("cails://app/"));

    // Open detached multi-window preview via binary Protobuf gRPC
    var previewReq = new ProtoWriter(32);
    previewReq.WriteStringField(1, "smoke-note");
    var previewCall = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("n-2", "/NotesService/OpenDetachedPreviewAsync", previewReq.ToArray()));
    await mainWin.MockWebView.SimulateJsMessageAsync(previewCall, new Uri("cails://app/"));

    var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
    while ((mainWin.MockWebView.SentMessagesToJs.Count < 2 || app.Windows.All.Count < 2) && DateTimeOffset.UtcNow < deadline)
    {
        await Task.Delay(5);
    }

    if (app.Windows.All.Count < 2)
    {
        Console.Error.WriteLine("MarkdownNotes smoke failed: detached preview window was not created.");
        return 1;
    }

    var embedded = app.Services.GetRequiredService<IAssetProvider>() is EmbeddedAssetProvider;
    Console.WriteLine($"MarkdownNotes smoke OK (windows={app.Windows.All.Count}, embeddedAssets={embedded}, indexBytes={htmlRes.Body.Length})");
    return 0;
}

app.OnReady(async ct =>
{
    await app.Windows.CreateMainAsync(new WindowOptions("MarkdownNotes", Width: 1120, Height: 760, InitialUri: app.Options.ResolveInitialUri()), ct: ct);
    app.Quit(0);
});

return await app.RunAsync();
