using System.Runtime.CompilerServices;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Desktop;
using Cails.Core.Hosting;
using Cails.Core.Mediator;
using Cails.Core.Mediator.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Mediator;

public sealed class CailsMediatorTests
{
    private sealed record MultiplyCommand(int A, int B) : IRequest<int>;
    private sealed record CounterStreamQuery(int Count) : IStreamRequest<int>;
    private sealed record SyncNotification(string Label) : INotification;

    private sealed class TraceLog
    {
        public List<string> Entries { get; } = [];
    }

    private sealed class MultiplyHandler(TraceLog trace) : IRequestHandler<MultiplyCommand, int>
    {
        public ValueTask<int> HandleAsync(MultiplyCommand request, CancellationToken ct = default)
        {
            trace.Entries.Add("handler");
            return ValueTask.FromResult(request.A * request.B);
        }
    }

    private sealed class OuterBehavior(TraceLog trace) : IPipelineBehavior<MultiplyCommand, int>
    {
        public async ValueTask<int> HandleAsync(MultiplyCommand request, RequestHandlerContinuation<int> continuation, CancellationToken ct = default)
        {
            trace.Entries.Add("outer:before");
            var res = await continuation(ct).ConfigureAwait(false);
            trace.Entries.Add("outer:after");
            return res + 1;
        }
    }

    private sealed class InnerBehavior(TraceLog trace) : IPipelineBehavior<MultiplyCommand, int>
    {
        public async ValueTask<int> HandleAsync(MultiplyCommand request, RequestHandlerContinuation<int> continuation, CancellationToken ct = default)
        {
            trace.Entries.Add("inner:before");
            var res = await continuation(ct).ConfigureAwait(false);
            trace.Entries.Add("inner:after");
            return res * 2;
        }
    }

    private sealed class CounterStreamHandler : IStreamRequestHandler<CounterStreamQuery, int>
    {
        public async IAsyncEnumerable<int> HandleStreamAsync(CounterStreamQuery request, [EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var i = 0; i < request.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
                yield return i * 5;
            }
        }
    }

    private sealed class SyncHandlerA(TraceLog trace) : INotificationHandler<SyncNotification>
    {
        public ValueTask HandleAsync(SyncNotification notification, CancellationToken ct = default)
        {
            trace.Entries.Add("A:" + notification.Label);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class SyncHandlerB(TraceLog trace) : INotificationHandler<SyncNotification>
    {
        public ValueTask HandleAsync(SyncNotification notification, CancellationToken ct = default)
        {
            trace.Entries.Add("B:" + notification.Label);
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task MediatorExecutesPipelineBehaviorsInOrderAndStreamsRequestsWithoutReflection()
    {
        var trace = new TraceLog();
        var services = new ServiceCollection();
        services.AddSingleton(trace);
        services.AddMediatorRequestHandler<MultiplyCommand, int, MultiplyHandler>();
        services.AddMediatorBehavior<MultiplyCommand, int, OuterBehavior>();
        services.AddMediatorBehavior<MultiplyCommand, int, InnerBehavior>();
        services.AddMediatorStreamHandler<CounterStreamQuery, int, CounterStreamHandler>();

        await using var sp = services.BuildServiceProvider();
        var mediator = sp.GetRequiredService<IMediator>();

        // Polymorphic SendAsync<int>(IRequest<int>) resolves via reflection-free registry
        IRequest<int> command = new MultiplyCommand(3, 4);
        var result = await mediator.SendAsync(command);

        Assert.Equal((3 * 4) * 2 + 1, result);
        Assert.Equal(["outer:before", "inner:before", "handler", "inner:after", "outer:after"], trace.Entries);

        var streamed = new List<int>();
        IStreamRequest<int> query = new CounterStreamQuery(4);
        await foreach (var item in mediator.CreateStream(query))
        {
            streamed.Add(item);
        }

        Assert.Equal([0, 5, 10, 15], streamed);
    }

    [Fact]
    public async Task MediatorPublishesToMultipleCSharpHandlersBroadcastsToWindowsAndDispatchesInboundJsNotifications()
    {
        var trace = new TraceLog();
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddSingleton(trace);
        builder.Services.AddCailsBridge(new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()));
        builder.Services.AddMediatorNotificationHandler<SyncNotification, SyncHandlerA>();
        builder.Services.AddMediatorNotificationHandler<SyncNotification, SyncHandlerB>();
        builder.Services.AddSingleton<INotificationProtoCodec>(new DelegateNotificationProtoCodec<SyncNotification>(
            "app:sync",
            static (w, n) => w.WriteStringField(1, n.Label),
            static data => new SyncNotification(DesktopProtoCodecs.DecodeString(data.Span))));

        await using var app = builder.Build();
        _ = app.Services.GetRequiredService<IBridgeHost>();
        var mediator = app.Services.GetRequiredService<IMediator>();

        var w1 = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("W1"));
        var w2 = (MockWindowHandle)await app.Windows.CreateAsync(new WindowOptions("W2"));
        var w3 = (MockWindowHandle)await app.Windows.CreateAsync(new WindowOptions("W3"));

        await mediator.PublishAsync(new SyncNotification("all-windows"));

        Assert.Equal(["A:all-windows", "B:all-windows"], trace.Entries);
        Assert.Single(w1.MockWebView.SentMessagesToJs);
        Assert.Single(w2.MockWebView.SentMessagesToJs);
        Assert.Single(w3.MockWebView.SentMessagesToJs);

        await mediator.PublishToWindowAsync(w2.Id, new SyncNotification("direct-w2"));
        Assert.Single(w1.MockWebView.SentMessagesToJs);
        Assert.Equal(2, w2.MockWebView.SentMessagesToJs.Count);
        Assert.Single(w3.MockWebView.SentMessagesToJs);

        var directFrame = GrpcEnvelopeCodec.Deserialize(w2.MockWebView.SentMessagesToJs[1]);
        Assert.Equal(GrpcWireKind.Notification, directFrame.Kind);
        Assert.Equal("app:sync", directFrame.Path);
        Assert.Equal("direct-w2", DesktopProtoCodecs.DecodeString(directFrame.UnpackMessageBytes().Span));

        // Inbound JS -> C# Mediator notification invokes both C# INotificationHandler<SyncNotification> handlers!
        var rawReceived = new TaskCompletionSource<BridgeNotificationPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var sub = mediator.SubscribeRaw("app:sync", e => rawReceived.TrySetResult(e));

        var jsWire = GrpcEnvelopeCodec.Serialize(
            GrpcEnvelopePayload.CreateNotification("app:sync", DesktopProtoCodecs.EncodeString("from-js")));
        await w1.MockWebView.SimulateJsMessageAsync(jsWire, new Uri("cails://app/"));

        var ev = await rawReceived.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(w1.Id, ev.SourceWindowId);
        Assert.Equal("from-js", DesktopProtoCodecs.DecodeString(ev.PayloadProto.Span));

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(2);
        while (!trace.Entries.Contains("B:from-js") && DateTimeOffset.UtcNow < deadline) { await Task.Delay(5); }
        Assert.Contains("A:from-js", trace.Entries);
        Assert.Contains("B:from-js", trace.Entries);
    }
}
