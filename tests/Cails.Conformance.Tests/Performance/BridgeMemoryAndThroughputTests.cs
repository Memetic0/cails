using Cails.Assets.Providers;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protobuf.Types;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Conformance.Tests.Performance;

public sealed class BridgeMemoryAndThroughputTests
{
    private const long MaxManagedHeapBytes = 25L * 1024 * 1024;
    private const long MaxRetainedDeltaBytes = 2L * 1024 * 1024;
    private const int WarmupCalls = 500;
    private const int StressCalls = 10_000;

    [Fact]
    public async Task TenThousandBinaryProtobufRpcCallsStayUnderHeapBudgetWithNoUnboundedGen2Growth()
    {
        var builder = CailsApp.CreateBuilder();
        builder.Options.ApplicationName = "HeapAudit";
        builder.Options.ApplicationId = "com.cails.heapaudit";
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge(new InMemoryAssetProvider([]));
        builder.Services.AddSingleton<IServiceInvokerRegistrar>(new EchoInvokerRegistrar());

        await using var app = builder.Build();
        _ = app.Services.GetRequiredService<IBridgeHost>();

        var win = (MockWindowHandle)await app.Windows.CreateMainAsync(
            new WindowOptions("HeapAudit", InitialUri: new Uri("cails://app/")));

        var origin = new Uri("cails://app/");
        var reqWriter = new ProtoWriter(32);
        reqWriter.WriteStringField(1, "ping-payload");
        var reqBytes = reqWriter.ToArray();

        // Warm up JIT, pools, and dictionaries.
        await RunBatchAsync(win, origin, reqBytes, 0, WarmupCalls);
        win.MockWebView.ClearSentMessages();

        ForceFullCompactingGc();
        var baselineHeap = GC.GetTotalMemory(forceFullCollection: true);

        // Execute 10,000 consecutive binary gRPC Protobuf RPCs (clearing the mock test recorder periodically
        // so the test harness list itself does not hold 10,000 test-only copies).
        const int batchSize = 500;
        for (var offset = 0; offset < StressCalls; offset += batchSize)
        {
            await RunBatchAsync(win, origin, reqBytes, WarmupCalls + offset, batchSize);
            win.MockWebView.ClearSentMessages();
        }

        ForceFullCompactingGc();
        var afterHeap = GC.GetTotalMemory(forceFullCollection: true);
        var retainedDelta = afterHeap - baselineHeap;

        Assert.True(
            afterHeap <= MaxManagedHeapBytes,
            $"Managed heap {afterHeap / (1024.0 * 1024.0):F2} MB exceeded 25 MB budget (G-P7.T2.S4).");

        Assert.True(
            retainedDelta <= MaxRetainedDeltaBytes,
            $"Retained heap grew by {retainedDelta / 1024.0:F1} KB across {StressCalls} RPC calls (baseline={baselineHeap}, after={afterHeap}).");
    }

    private static async Task RunBatchAsync(MockWindowHandle win, Uri origin, byte[] reqBytes, int startId, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var beforeCount = win.MockWebView.SentMessagesToJs.Count;
            var callWire = GrpcEnvelopeCodec.Serialize(
                GrpcEnvelopePayload.CreateUnaryCall($"c-{startId + i}", "/EchoService/EchoAsync", reqBytes));
            await win.MockWebView.SimulateJsMessageAsync(callWire, origin);

            var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
            while (win.MockWebView.SentMessagesToJs.Count <= beforeCount && DateTimeOffset.UtcNow < deadline)
            {
                await Task.Yield();
            }

            Assert.True(win.MockWebView.SentMessagesToJs.Count > beforeCount, $"RPC call {startId + i} timed out.");
            var replyWire = win.MockWebView.SentMessagesToJs[^1];
            var env = GrpcEnvelopeCodec.Deserialize(replyWire);
            Assert.Equal(GrpcWireKind.UnaryReply, env.Kind);
            Assert.Null(env.Error);
        }
    }

    private static void ForceFullCompactingGc()
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    private sealed class EchoInvokerRegistrar : IServiceInvokerRegistrar
    {
        public void Register(IServiceInvokerRegistry registry)
        {
            registry.Register(DelegateServiceMethodInvoker.CreateUnary("EchoService", "EchoAsync", static (payload, _) =>
            {
                var reader = new ProtoReader(payload.Span);
                var msg = string.Empty;
                while (reader.TryReadTag(out var field, out var wire))
                {
                    if (field == 1 && wire == ProtoWireType.LengthDelimited) { msg = reader.ReadString(); }
                    else { reader.SkipField(wire); }
                }

                var writer = new ProtoWriter(msg.Length + 8);
                writer.WriteStringField(1, msg);
                return ValueTask.FromResult<ReadOnlyMemory<byte>>(writer.ToArray());
            }));
        }
    }
}
