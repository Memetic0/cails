using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Bridge;

public sealed class MultiWindowCallIsolationTests
{
    [Fact]
    public async Task ConcurrentWindowsWithIdenticalCallIdDoNotCollideOrCancelEachOther()
    {
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge();
        await using var app = builder.Build();
        _ = app.Services.GetRequiredService<IBridgeHost>();

        var winAEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWinA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var winACancelled = 0;

        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Work", "Run", async (req, ctx) =>
        {
            var r = new ProtoReader(req.Span);
            r.TryReadTag(out _, out _);
            var tag = r.ReadString();

            if (tag == "A")
            {
                winAEntered.TrySetResult();
                try
                {
                    await releaseWinA.Task.WaitAsync(ctx.CancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    Interlocked.Exchange(ref winACancelled, 1);
                    throw;
                }
            }

            var w = new ProtoWriter(16);
            w.WriteStringField(1, $"ok:{tag}");
            return w.ToArray();
        }));

        var winA = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("A", InitialUri: new Uri("cails://app/")), "win-a");
        var winB = (MockWindowHandle)await app.Windows.CreateAsync(new WindowOptions("B", InitialUri: new Uri("cails://app/")), "win-b");

        static string MakeCall(string callId, string payloadTag)
        {
            var w = new ProtoWriter(16);
            w.WriteStringField(1, payloadTag);
            return GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall(callId, "/Work/Run", w.ToArray()));
        }

        // Start call "c:1" on Window A (holds open).
        await winA.MockWebView.SimulateJsMessageAsync(MakeCall("c:1", "A"), new Uri("cails://app/"));
        await winAEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Window B sends Cancel for "c:1" — must NOT cancel Window A's "c:1"!
        await winB.MockWebView.SimulateJsMessageAsync(
            GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateCancel("c:1")),
            new Uri("cails://app/"));

        // Window B simultaneously invokes its own "c:1" — must succeed without collision!
        await winB.MockWebView.SimulateJsMessageAsync(MakeCall("c:1", "B"), new Uri("cails://app/"));
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
        while (winB.MockWebView.SentMessagesToJs.Count == 0 && DateTimeOffset.UtcNow < deadline) { await Task.Delay(5); }

        Assert.Single(winB.MockWebView.SentMessagesToJs);
        var replyB = GrpcEnvelopeCodec.Deserialize(winB.MockWebView.SentMessagesToJs[0]);
        Assert.Equal(GrpcWireKind.UnaryReply, replyB.Kind);
        var rb = new ProtoReader(replyB.UnpackMessageBytes().Span);
        Assert.True(rb.TryReadTag(out _, out _));
        Assert.Equal("ok:B", rb.ReadString());

        // Now release Window A and verify it completed cleanly (never cancelled by Window B).
        releaseWinA.TrySetResult();
        deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
        while (winA.MockWebView.SentMessagesToJs.Count == 0 && DateTimeOffset.UtcNow < deadline) { await Task.Delay(5); }

        Assert.Equal(0, Volatile.Read(ref winACancelled));
        Assert.Single(winA.MockWebView.SentMessagesToJs);
        var replyA = GrpcEnvelopeCodec.Deserialize(winA.MockWebView.SentMessagesToJs[0]);
        Assert.Equal(GrpcWireKind.UnaryReply, replyA.Kind);
        var ra = new ProtoReader(replyA.UnpackMessageBytes().Span);
        Assert.True(ra.TryReadTag(out _, out _));
        Assert.Equal("ok:A", ra.ReadString());
    }
}
