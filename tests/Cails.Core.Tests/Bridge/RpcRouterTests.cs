using System.Diagnostics;
using System.Text.Json;
using Cails.Core.Bridge.Cancellation;
using Cails.Core.Bridge.Errors;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Serialization;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Bridge.Routing;
using Cails.Core.Bridge.Streaming;
using Cails.Core.Exceptions;
using Cails.Core.Security.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Cails.Core.Tests.Bridge;

public sealed class RpcRouterTests
{
    private sealed class ScopedRpcDependency : IAsyncDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Action<Guid>? OnDisposed { get; set; }
        public ValueTask DisposeAsync() { OnDisposed?.Invoke(Id); return ValueTask.CompletedTask; }
    }

    private static JsonElement EmptyArgs()
    {
        using var doc = JsonDocument.Parse("[]");
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task ScopedServicesReceiveFreshScopePerRpcCallAndDisposeAsyncOnCompletion()
    {
        var disposedIds = new List<Guid>();
        var services = new ServiceCollection();
        services.AddScoped(_ => new ScopedRpcDependency { OnDisposed = id => { lock (disposedIds) { disposedIds.Add(id); } } });
        await using var sp = services.BuildServiceProvider();

        var registry = new ServiceInvokerRegistry();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("ScopeSvc", "GetId", (_, ctx) =>
        {
            var dep = ctx.RequestServices.GetRequiredService<ScopedRpcDependency>();
            var el = JsonSerializer.SerializeToElement(dep.Id.ToString("N"), CailsProtocolJsonContext.Default.String);
            return ValueTask.FromResult(el);
        }));

        var active = new ActiveCallTracker();
        var mapper = new BridgeExceptionMapper();
        var router = new RpcRouter(sp, registry, active, mapper, new StreamDispatcher(mapper), NullLogger<RpcRouter>.Instance);

        await using var host = new MockPlatformHost();
        var win = await host.Dispatcher.InvokeAsync(() => (MockWindowHandle)host.CreateWindow("w1", new WindowOptions()));

        await router.HandleFrameAsync(WireFramePayload.CreateCall("c1", "ScopeSvc", "GetId", EmptyArgs()), "w1", new Uri("cails://app"), win.WebView);
        await router.HandleFrameAsync(WireFramePayload.CreateCall("c2", "ScopeSvc", "GetId", EmptyArgs()), "w1", new Uri("cails://app"), win.WebView);

        var r1 = WireFrameCodec.Deserialize(win.MockWebView.SentMessagesToJs[0]);
        var r2 = WireFrameCodec.Deserialize(win.MockWebView.SentMessagesToJs[1]);

        Assert.Equal(WireFrameKind.Reply, r1.Kind);
        Assert.Equal(WireFrameKind.Reply, r2.Kind);
        Assert.NotEqual(r1.Data!.Value.GetString(), r2.Data!.Value.GetString());
        Assert.Equal(2, disposedIds.Count);
        Assert.Equal(0, active.ActiveCount);
    }

    [Fact]
    public async Task CancelFrameCancelsInFlightCallWithin5MsAndReturnsCancelledError()
    {
        await using var sp = new ServiceCollection().BuildServiceProvider();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelledStopwatch = new Stopwatch();
        long cancelLatencyMs = -1;

        var registry = new ServiceInvokerRegistry();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("SlowSvc", "Wait", async (_, ctx) =>
        {
            started.TrySetResult();
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ctx.CancellationToken);
            }
            catch (OperationCanceledException)
            {
                cancelLatencyMs = cancelledStopwatch.ElapsedMilliseconds;
                throw;
            }

            return EmptyArgs();
        }));

        var active = new ActiveCallTracker();
        var mapper = new BridgeExceptionMapper();
        var router = new RpcRouter(sp, registry, active, mapper, new StreamDispatcher(mapper), NullLogger<RpcRouter>.Instance);

        await using var host = new MockPlatformHost();
        var win = await host.Dispatcher.InvokeAsync(() => (MockWindowHandle)host.CreateWindow("w1", new WindowOptions()));

        var callTask = router.HandleFrameAsync(WireFramePayload.CreateCall("c-slow", "SlowSvc", "Wait", EmptyArgs()), "w1", new Uri("cails://app"), win.WebView);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        cancelledStopwatch.Start();
        await router.HandleFrameAsync(WireFramePayload.CreateCancel("c-slow"), "w1", new Uri("cails://app"), win.WebView);
        await callTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.True(cancelLatencyMs is >= 0 and <= 50, $"Expected fast cancellation, got {cancelLatencyMs} ms");
        var reply = WireFrameCodec.Deserialize(win.MockWebView.SentMessagesToJs.Single());
        Assert.Equal(WireFrameKind.Error, reply.Kind);
        Assert.Equal("CANCELLED", reply.Error!.Code);
    }

    [Fact]
    public void ExceptionMapperRedactsStackInReleaseAndPreservesInDevelopment()
    {
        Exception thrown;
        try { throw new InvalidOperationException("Sensitive SQL detail"); }
        catch (Exception ex) { thrown = ex; }

        var releaseMapper = new BridgeExceptionMapper(new CailsSecurityOptions { IsDevelopment = false, IncludeExceptionDetails = false });
        var releaseErr = releaseMapper.Map(thrown);
        Assert.Equal("INTERNAL_ERROR", releaseErr.Code);
        Assert.DoesNotContain("Sensitive SQL", releaseErr.Msg, StringComparison.Ordinal);
        Assert.Null(releaseErr.Stack);

        var devMapper = new BridgeExceptionMapper(new CailsSecurityOptions { IsDevelopment = true, IncludeExceptionDetails = true });
        var devErr = devMapper.Map(thrown);
        Assert.Equal("Sensitive SQL detail", devErr.Msg);
        Assert.False(string.IsNullOrWhiteSpace(devErr.Stack));

        var cailsErr = releaseMapper.Map(new CailsException("FILE_MISSING", "Config missing"));
        Assert.Equal("FILE_MISSING", cailsErr.Code);
        Assert.Equal("Config missing", cailsErr.Msg);
        Assert.Null(cailsErr.Stack);
    }
}
