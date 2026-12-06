using System.Diagnostics;
using Cails.Core.Bridge.Cancellation;
using Cails.Core.Bridge.Errors;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Bridge.Routing;
using Cails.Core.Bridge.Streaming;
using Cails.Core.Desktop;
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

    [Fact]
    public async Task ScopedServicesReceiveFreshScopePerGrpcCallAndDisposeAsyncOnCompletion()
    {
        var disposedIds = new List<Guid>();
        var services = new ServiceCollection();
        services.AddScoped(_ => new ScopedRpcDependency { OnDisposed = id => { lock (disposedIds) { disposedIds.Add(id); } } });
        await using var sp = services.BuildServiceProvider();

        var registry = new ServiceInvokerRegistry();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("ScopeSvc", "GetId", (_, ctx) =>
        {
            var dep = ctx.RequestServices.GetRequiredService<ScopedRpcDependency>();
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeString(dep.Id.ToString("N")));
        }));

        var active = new ActiveCallTracker();
        var mapper = new BridgeExceptionMapper();
        var router = new RpcRouter(sp, registry, active, mapper, new StreamDispatcher(mapper), NullLogger<RpcRouter>.Instance);

        await using var host = new MockPlatformHost();
        var win = await host.Dispatcher.InvokeAsync(() => (MockWindowHandle)host.CreateWindow("w1", new WindowOptions()));

        await router.HandleFrameAsync(GrpcEnvelopePayload.CreateUnaryCall("c1", "/ScopeSvc/GetId", []), "w1", new Uri("cails://app"), win.WebView);
        await router.HandleFrameAsync(GrpcEnvelopePayload.CreateUnaryCall("c2", "/ScopeSvc/GetId", []), "w1", new Uri("cails://app"), win.WebView);

        var r1 = GrpcEnvelopeCodec.Deserialize(win.MockWebView.SentMessagesToJs[0]);
        var r2 = GrpcEnvelopeCodec.Deserialize(win.MockWebView.SentMessagesToJs[1]);

        Assert.Equal(GrpcWireKind.UnaryReply, r1.Kind);
        Assert.Equal(GrpcWireKind.UnaryReply, r2.Kind);
        Assert.NotEqual(DesktopProtoCodecs.DecodeString(r1.UnpackMessageBytes().Span), DesktopProtoCodecs.DecodeString(r2.UnpackMessageBytes().Span));
        Assert.Equal(2, disposedIds.Count);
        Assert.Equal(0, active.ActiveCount);
    }

    [Fact]
    public async Task CancelFrameCancelsInFlightCallQuicklyAndReturnsGrpcCancelledTrailer()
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

            return ReadOnlyMemory<byte>.Empty;
        }));

        var active = new ActiveCallTracker();
        var mapper = new BridgeExceptionMapper();
        var router = new RpcRouter(sp, registry, active, mapper, new StreamDispatcher(mapper), NullLogger<RpcRouter>.Instance);

        await using var host = new MockPlatformHost();
        var win = await host.Dispatcher.InvokeAsync(() => (MockWindowHandle)host.CreateWindow("w1", new WindowOptions()));

        var callTask = router.HandleFrameAsync(GrpcEnvelopePayload.CreateUnaryCall("c-slow", "/SlowSvc/Wait", []), "w1", new Uri("cails://app"), win.WebView);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        cancelledStopwatch.Start();
        await router.HandleFrameAsync(GrpcEnvelopePayload.CreateCancel("c-slow"), "w1", new Uri("cails://app"), win.WebView);
        await callTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.True(cancelLatencyMs is >= 0 and <= 50, $"Expected fast cancellation, got {cancelLatencyMs} ms");
        var reply = GrpcEnvelopeCodec.Deserialize(win.MockWebView.SentMessagesToJs.Single());
        Assert.Equal(GrpcWireKind.Trailers, reply.Kind);
        Assert.Equal(GrpcStatusCode.Cancelled, reply.Error!.Status);
        Assert.Equal("CANCELLED", reply.Error.Code);
    }

    [Fact]
    public void ExceptionMapperMapsCanonicalGrpcStatusesAndRedactsStackInRelease()
    {
        Exception thrown;
        try { throw new InvalidOperationException("Sensitive SQL detail"); }
        catch (Exception ex) { thrown = ex; }

        var releaseMapper = new BridgeExceptionMapper(new CailsSecurityOptions { IsDevelopment = false, IncludeExceptionDetails = false });
        var releaseErr = releaseMapper.Map(thrown);
        Assert.Equal(GrpcStatusCode.Internal, releaseErr.Status);
        Assert.Equal("INTERNAL_ERROR", releaseErr.Code);
        Assert.DoesNotContain("Sensitive SQL", releaseErr.Message, StringComparison.Ordinal);
        Assert.Null(releaseErr.Stack);

        var devMapper = new BridgeExceptionMapper(new CailsSecurityOptions { IsDevelopment = true, IncludeExceptionDetails = true });
        var devErr = devMapper.Map(thrown);
        Assert.Equal("Sensitive SQL detail", devErr.Message);
        Assert.False(string.IsNullOrWhiteSpace(devErr.Stack));

        var cailsErr = releaseMapper.Map(new CailsException("FILE_MISSING", "Config missing"));
        Assert.Equal(GrpcStatusCode.FailedPrecondition, cailsErr.Status);
        Assert.Equal("FILE_MISSING", cailsErr.Code);
        Assert.Equal("Config missing", cailsErr.Message);
        Assert.Null(cailsErr.Stack);

        Assert.Equal(GrpcStatusCode.NotFound, releaseMapper.Map(new KeyNotFoundException("missing")).Status);
        Assert.Equal(GrpcStatusCode.PermissionDenied, releaseMapper.Map(new UnauthorizedAccessException("denied")).Status);
        Assert.Equal(GrpcStatusCode.InvalidArgument, releaseMapper.Map(new ArgumentException("bad")).Status);
    }
}
