using System.Runtime.CompilerServices;
using System.Text.Json;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Core.Bridge.Cancellation;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Serialization;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Bridge;

public sealed class StreamAndWindowCleanupTests
{
    private static async IAsyncEnumerable<JsonElement> ProduceSequenceAsync(
        int count,
        [EnumeratorCancellation] CancellationToken ct)
    {
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            yield return JsonSerializer.SerializeToElement(i, CailsProtocolJsonContext.Default.Int32);
            if (i % 500 == 0)
            {
                await Task.Yield();
            }
        }
    }

    private static async IAsyncEnumerable<JsonElement> ProduceInfiniteAsync(
        TaskCompletionSource started,
        TaskCompletionSource cancelled,
        [EnumeratorCancellation] CancellationToken ct)
    {
        started.TrySetResult();
        try
        {
            var i = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                yield return JsonSerializer.SerializeToElement(i++, CailsProtocolJsonContext.Default.Int32);
                await Task.Delay(20, ct);
            }
        }
        finally
        {
            if (ct.IsCancellationRequested)
            {
                cancelled.TrySetResult();
            }
        }
    }

    [Fact]
    public async Task StreamingPumpDelivers10000ItemsInExactOrder()
    {
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge(new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()));
        await using var app = builder.Build();

        _ = app.Services.GetRequiredService<IBridgeHost>();
        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();
        registry.Register(DelegateServiceMethodInvoker.CreateStream("StreamSvc", "TenK", (_, ctx) => ProduceSequenceAsync(10_000, ctx.CancellationToken)));

        var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("Stream"));
        var callJson = WireFrameCodec.Serialize(WireFramePayload.CreateCall("s1", "StreamSvc", "TenK", JsonDocument.Parse("[]").RootElement));
        await win.MockWebView.SimulateJsMessageAsync(callJson, new Uri("cails://app/"));

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(10);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (win.MockWebView.SentMessagesToJs.Count == 10_001)
            {
                break;
            }

            await Task.Delay(10);
        }

        var frames = win.MockWebView.SentMessagesToJs.Select(WireFrameCodec.Deserialize).ToArray();
        Assert.Equal(10_001, frames.Length);
        for (var i = 0; i < 10_000; i++)
        {
            Assert.Equal(WireFrameKind.StreamChunk, frames[i].Kind);
            Assert.Equal(i, frames[i].Seq);
            Assert.Equal(i, frames[i].Data!.Value.GetInt32());
        }

        Assert.Equal(WireFrameKind.StreamEnd, frames[10_000].Kind);
        Assert.Null(frames[10_000].Error);
    }

    [Fact]
    public async Task ClosingWindowMidStreamImmediatelyCancelsBackendEnumerator()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge(new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()));
        await using var app = builder.Build();
        app.Windows.KeepAlive = true;

        _ = app.Services.GetRequiredService<IBridgeHost>();
        var tracker = app.Services.GetRequiredService<IActiveCallTracker>();
        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();
        registry.Register(DelegateServiceMethodInvoker.CreateStream("StreamSvc", "Forever", (_, ctx) => ProduceInfiniteAsync(started, cancelled, ctx.CancellationToken)));

        var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("Closable"));
        var callJson = WireFrameCodec.Serialize(WireFramePayload.CreateCall("s-inf", "StreamSvc", "Forever", JsonDocument.Parse("[]").RootElement));
        await win.MockWebView.SimulateJsMessageAsync(callJson, new Uri("cails://app/"));

        await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(1, tracker.ActiveCount);

        await app.Windows.CloseAsync(win.Id);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(3));

        var waitUntil = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(2);
        while (tracker.ActiveCount > 0 && DateTimeOffset.UtcNow < waitUntil)
        {
            await Task.Delay(10);
        }

        Assert.Equal(0, tracker.ActiveCount);
    }
}
