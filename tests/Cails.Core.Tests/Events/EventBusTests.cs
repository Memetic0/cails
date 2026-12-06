using System.Text.Json;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Serialization;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Events;
using Cails.Core.Events.Types;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Events;

public sealed class EventBusTests
{
    [Fact]
    public async Task BroadcastDeliversToAllThreeWindowsAndTargetedEmitDeliversToOneWindowOnly()
    {
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge(new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()));
        await using var app = builder.Build();

        _ = app.Services.GetRequiredService<IBridgeHost>();
        var eventBus = app.Services.GetRequiredService<IEventBus>();

        var w1 = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("W1"));
        var w2 = (MockWindowHandle)await app.Windows.CreateAsync(new WindowOptions("W2"));
        var w3 = (MockWindowHandle)await app.Windows.CreateAsync(new WindowOptions("W3"));

        var payload = JsonSerializer.SerializeToElement("sync-now", CailsProtocolJsonContext.Default.String);
        await eventBus.EmitAsync("app:broadcast", payload);

        Assert.Single(w1.MockWebView.SentMessagesToJs);
        Assert.Single(w2.MockWebView.SentMessagesToJs);
        Assert.Single(w3.MockWebView.SentMessagesToJs);

        var targetPayload = JsonSerializer.SerializeToElement(99, CailsProtocolJsonContext.Default.Int32);
        await eventBus.EmitToWindowAsync(w2.Id, "window:direct", targetPayload);

        Assert.Single(w1.MockWebView.SentMessagesToJs);
        Assert.Equal(2, w2.MockWebView.SentMessagesToJs.Count);
        Assert.Single(w3.MockWebView.SentMessagesToJs);

        var directFrame = WireFrameCodec.Deserialize(w2.MockWebView.SentMessagesToJs[1]);
        Assert.Equal("window:direct", directFrame.Name);
        Assert.Equal(99, directFrame.Data!.Value.GetInt32());

        // JS -> C# event subscription
        var received = new TaskCompletionSource<BridgeEventPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var sub = eventBus.Subscribe("ui:clicked", e => received.TrySetResult(e));

        var jsEvent = WireFrameCodec.Serialize(WireFramePayload.CreateEvent("ui:clicked", JsonSerializer.SerializeToElement("btn-save", CailsProtocolJsonContext.Default.String)));
        await w1.MockWebView.SimulateJsMessageAsync(jsEvent, new Uri("cails://app/"));

        var ev = await received.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(w1.Id, ev.SourceWindowId);
        Assert.Equal("btn-save", ev.Data.GetString());
    }
}
