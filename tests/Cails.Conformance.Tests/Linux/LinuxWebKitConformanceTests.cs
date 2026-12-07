using System.Runtime.CompilerServices;
using System.Text.Json;
using Cails.Assets.Blobs;
using Cails.Assets.Pipeline.Types;
using Cails.Conformance.Tests.Harness;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Desktop;
using Cails.Core.Exceptions;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Linux.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Conformance.Tests.Linux;

[Collection("LinuxGtk")]
public sealed class LinuxWebKitConformanceTests(ITestOutputHelper output)
{
    private static byte[] EncodeInt(int value)
    {
        var w = new ProtoWriter(8);
        w.WriteInt32Field(1, value);
        return w.ToArray();
    }

    private static (int A, int B) DecodeTwoInts(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        int a = 0, b = 0;
        while (r.TryReadTag(out var f, out var wt))
        {
            if (f == 1) { a = r.ReadInt32(); }
            else if (f == 2) { b = r.ReadInt32(); }
            else { r.SkipField(wt); }
        }

        return (a, b);
    }

    [Fact]
    public async Task LiveLinuxWebKit2GtkFullBridgeConformanceAndZeroTcpPorts()
    {
        if (!OperatingSystem.IsLinux()) { return; }
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            output.WriteLine("Skipping live GTK/WebKit2GTK conformance: neither DISPLAY nor WAYLAND_DISPLAY is set.");
            return;
        }

        var reportTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var serverSawCancellation = 0;

        var blobPayload = new byte[4096];
        var expectedBlobChecksum = 0;
        for (var i = 0; i < blobPayload.Length; i++)
        {
            blobPayload[i] = (byte)(i % 251);
            expectedBlobChecksum += blobPayload[i];
        }

        var assets = ConformanceAssets.CreateProvider();
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new LinuxPlatformHost());
        builder.Services.AddCailsBridge(assets);
        await using var app = builder.Build();

        _ = app.Services.GetRequiredService<IBridgeHost>();
        var blobStore = app.Services.GetRequiredService<IBlobStore>();
        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Add", (req, _) =>
        {
            var (a, b) = DecodeTwoInts(req.Span);
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(EncodeInt(a + b));
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Ping", (req, _) =>
            ValueTask.FromResult<ReadOnlyMemory<byte>>(EncodeInt(DecodeTwoInts(req.Span).A))));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Fail", (_, _) =>
            ValueTask.FromException<ReadOnlyMemory<byte>>(new CailsException("ERR_DEMO", "Simulated typed error"))));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Slow", async (_, ctx) =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ctx.CancellationToken).ConfigureAwait(false);
                return EncodeInt(1);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Exchange(ref serverSawCancellation, 1);
                throw;
            }
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateStream("Math", "Range", (req, ctx) =>
            ProduceRangeAsync(DecodeTwoInts(req.Span).A, ctx.CancellationToken)));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Blob", "Create", (_, _) =>
        {
            var ticket = blobStore.Register(blobPayload, "application/octet-stream", consumeOnce: true);
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeString(ticket.Path));
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Conformance", "Report", (req, _) =>
        {
            reportTcs.TrySetResult(DesktopProtoCodecs.DecodeString(req.Span));
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeBool(true));
        }));

        var listeningPortsWhileActive = -1;
        var framelessWindowVerified = false;

        app.OnReady(async ct =>
        {
            var secondary = await app.Windows.CreateAsync(new WindowOptions("Secondary")
            {
                Width = 400,
                Height = 300,
                InitialUri = new Uri("cails://app/secondary.html"),
            }, "secondary", ct).ConfigureAwait(false);

            var main = await app.Windows.CreateMainAsync(new WindowOptions("Conformance Main")
            {
                Width = 640,
                Height = 480,
                InitialUri = new Uri("cails://app/index.html"),
            }, "main", ct).ConfigureAwait(false);

            var frameless = await app.Windows.CreateAsync(new WindowOptions("Frameless")
            {
                Width = 320,
                Height = 200,
                Frameless = true,
                Resizable = true,
            }, "frameless", ct).ConfigureAwait(false);

            await app.Dispatcher.InvokeAsync(() =>
            {
                frameless.SetTitle("Frameless Updated");
                frameless.SetBounds(new WindowBounds(20, 20, 360, 240));
                frameless.SetAlwaysOnTop(true);
                frameless.Close();
                framelessWindowVerified = true;
            }, ct).ConfigureAwait(false);

            listeningPortsWhileActive = ProcessSocketInspector.CountCurrentProcessListeningTcpSockets();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));
            try
            {
                _ = await reportTcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            finally
            {
                _ = main;
                _ = secondary;
                app.Quit(0);
            }
        });

        using var runCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var exitCode = await app.RunAsync(runCts.Token);

        Assert.Equal(0, exitCode);
        Assert.True(framelessWindowVerified);
        Assert.Equal(0, listeningPortsWhileActive);
        Assert.True(reportTcs.Task.IsCompletedSuccessfully, "WebKit2GTK conformance JS did not report back within timeout.");

        var reportJson = await reportTcs.Task;
        output.WriteLine($"WebKit2GTK Binary gRPC Conformance Report: {reportJson}");

        using var doc = JsonDocument.Parse(reportJson);
        var root = doc.RootElement;

        Assert.Equal(string.Empty, root.GetProperty("failure").GetString());
        Assert.True(root.GetProperty("isSecureContext").GetBoolean());
        Assert.Equal("cails://app", root.GetProperty("origin").GetString());
        Assert.Equal("ESM_LOADED_OK", root.GetProperty("esModuleMarker").GetString());
        Assert.Equal(42, root.GetProperty("unarySum").GetInt32());
        Assert.Equal("ERR_DEMO", root.GetProperty("errorCode").GetString());
        Assert.True(root.GetProperty("abortCancelled").GetBoolean());
        Assert.Equal(1, Volatile.Read(ref serverSawCancellation));
        Assert.Equal(100, root.GetProperty("streamCount").GetInt32());
        Assert.Equal(4950, root.GetProperty("streamSum").GetInt32());
        Assert.Equal(blobPayload.Length, root.GetProperty("blobLength").GetInt32());
        Assert.Equal(expectedBlobChecksum, root.GetProperty("blobChecksum").GetInt32());
        Assert.Equal("ECHO:PING_42", root.GetProperty("crossWindowEcho").GetString());

        var medianLatencyMs = root.GetProperty("medianLatencyMs").GetDouble();
        output.WriteLine($"Linux WebKit2GTK median binary gRPC latency: {medianLatencyMs:F3} ms");
        Assert.True(medianLatencyMs < 15.0, $"Expected low in-memory gRPC latency, got {medianLatencyMs:F3} ms.");
    }

    [Fact]
    public async Task LiveLinuxWebKit2GtkBlocksSubframeBridgeInjectionAndForgedRpc()
    {
        if (!OperatingSystem.IsLinux()) { return; }
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            output.WriteLine("Skipping live GTK/WebKit2GTK iframe isolation test: neither DISPLAY nor WAYLAND_DISPLAY is set.");
            return;
        }

        var reportTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secretPingCalls = 0;

        var forgedFrame = GrpcEnvelopeCodec.Serialize(new GrpcEnvelopePayload(
            Id: "forged-subframe-call",
            Kind: GrpcWireKind.UnaryCall,
            Path: "/Math/SecretPing",
            GrpcFrame: GrpcFrameCodec.PackDataFrame(ReadOnlySpan<byte>.Empty)));

        var assets = ConformanceAssets.CreateIframeIsolationProvider(forgedFrame);
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new LinuxPlatformHost());
        builder.Services.AddCailsBridge(
            assets,
            configureAssets: opts => opts.ContentSecurityPolicy =
                "default-src 'self' data: blob: cails:; script-src 'self' cails: 'unsafe-inline' data:; frame-src 'self' cails: data:;");
        await using var app = builder.Build();

        _ = app.Services.GetRequiredService<IBridgeHost>();
        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "SecretPing", (_, _) =>
        {
            Interlocked.Increment(ref secretPingCalls);
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(EncodeInt(1));
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Conformance", "Report", (req, _) =>
        {
            reportTcs.TrySetResult(DesktopProtoCodecs.DecodeString(req.Span));
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeBool(true));
        }));

        app.OnReady(async ct =>
        {
            _ = await app.Windows.CreateMainAsync(new WindowOptions("Iframe Isolation Main")
            {
                Width = 500,
                Height = 400,
                InitialUri = new Uri("cails://app/index.html"),
            }, "main", ct).ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                _ = await reportTcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            finally
            {
                app.Quit(0);
            }
        });

        using var runCts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var exitCode = await app.RunAsync(runCts.Token);

        Assert.Equal(0, exitCode);
        Assert.True(reportTcs.Task.IsCompletedSuccessfully, "Iframe isolation parent script did not report within timeout.");

        var reportJson = await reportTcs.Task;
        output.WriteLine($"WebKit2GTK Iframe Isolation Report: {reportJson}");

        using var doc = JsonDocument.Parse(reportJson);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("topHasBridge").GetBoolean());

        var subframes = root.GetProperty("subframes");
        foreach (var kind in new[] { "same-origin", "sandboxed" })
        {
            Assert.True(subframes.TryGetProperty(kind, out var sub), $"Subframe '{kind}' did not execute.");
            Assert.False(sub.GetProperty("hasBridge").GetBoolean(), $"Subframe '{kind}' must NOT have window.__cails injected.");
            Assert.True(sub.GetProperty("posted").GetBoolean(), $"Subframe '{kind}' should have attempted webkit postMessage.");
        }

        Assert.Equal(0, Volatile.Read(ref secretPingCalls));
    }

    [Fact]
    public async Task LiveLinuxWebKit2GtkBlocksSandboxedNullOriginCorsAndSurvivesDispatcherPostException()
    {
        if (!OperatingSystem.IsLinux()) { return; }
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            output.WriteLine("Skipping live GTK/WebKit2GTK CORS & dispatcher fault test: neither DISPLAY nor WAYLAND_DISPLAY is set.");
            return;
        }

        var corsReportTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcherRecovered = false;

        var indexHtml = """
            <!doctype html>
            <html><body>
            <script>
              window.addEventListener('message', async (ev) => {
                const { ProtoWriter } = window.__cails;
                const payload = new ProtoWriter().writeStringField(1, JSON.stringify(ev.data)).finish();
                await window.__cails.unary('/Conformance/CorsReport', payload, () => true);
              });
              const frame = document.createElement('iframe');
              frame.setAttribute('sandbox', 'allow-scripts');
              frame.src = '/sandboxed-cors.html';
              document.body.appendChild(frame);
            </script>
            </body></html>
            """;

        var sandboxedHtml = """
            <!doctype html>
            <html><body>
            <script>
              (async () => {
                try {
                  const res = await fetch('cails://app/secret.txt');
                  const txt = await res.text();
                  parent.postMessage({ blocked: false, status: res.status, body: txt }, '*');
                } catch (err) {
                  parent.postMessage({ blocked: true, error: String(err) }, '*');
                }
              })();
            </script>
            </body></html>
            """;

        var assets = new Cails.Assets.Providers.InMemoryAssetProvider(new Dictionary<string, Cails.Assets.Providers.Types.AssetEntry>
        {
            ["/index.html"] = new(System.Text.Encoding.UTF8.GetBytes(indexHtml), "text/html; charset=utf-8", "e1", false),
            ["/sandboxed-cors.html"] = new(System.Text.Encoding.UTF8.GetBytes(sandboxedHtml), "text/html; charset=utf-8", "e3", false),
            ["/secret.txt"] = new("TOP_SECRET_ASSET"u8.ToArray(), "text/plain; charset=utf-8", "e2", false),
        });

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new LinuxPlatformHost());
        builder.Services.AddCailsBridge(
            assets,
            configureAssets: opts => opts.ContentSecurityPolicy =
                "default-src 'self' cails:; script-src 'self' 'unsafe-inline' cails:; frame-src 'self' cails:;");
        await using var app = builder.Build();

        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Conformance", "CorsReport", (req, _) =>
        {
            corsReportTcs.TrySetResult(DesktopProtoCodecs.DecodeString(req.Span));
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeBool(true));
        }));

        app.OnReady(async ct =>
        {
            // Posting a throwing delegate to LinuxUiDispatcher must NOT crash the GTK loop via UnmanagedCallersOnly unwind.
            app.Dispatcher.Post(() => throw new InvalidOperationException("Simulated UI callback fault"));
            dispatcherRecovered = await app.Dispatcher.InvokeAsync(() => true, ct).ConfigureAwait(false);

            _ = await app.Windows.CreateMainAsync(new WindowOptions("CORS Isolation")
            {
                Width = 420,
                Height = 320,
                InitialUri = new Uri("cails://app/index.html"),
            }, "cors-main", ct).ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                _ = await corsReportTcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            finally
            {
                app.Quit(0);
            }
        });

        using var runCts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var exitCode = await app.RunAsync(runCts.Token);

        Assert.Equal(0, exitCode);
        Assert.True(dispatcherRecovered, "LinuxUiDispatcher did not survive a throwing Post callback.");
        Assert.True(corsReportTcs.Task.IsCompletedSuccessfully, "Sandboxed CORS report did not arrive.");
        using var doc = JsonDocument.Parse(await corsReportTcs.Task);
        Assert.True(doc.RootElement.GetProperty("blocked").GetBoolean(), $"Sandboxed null-origin fetch must be blocked: {doc.RootElement}");
    }

    private static async IAsyncEnumerable<ReadOnlyMemory<byte>> ProduceRangeAsync(
        int count,
        [EnumeratorCancellation] CancellationToken ct)
    {
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            yield return EncodeInt(i);
            if ((i & 31) == 31) { await Task.Yield(); }
        }
    }
}
