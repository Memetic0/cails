using System.Runtime.CompilerServices;
using System.Text.Json;
using Cails.Assets.Blobs;
using Cails.Conformance.Tests.Harness;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol.Serialization;
using Cails.Core.DependencyInjection;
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
    [Fact]
    public async Task LiveLinuxWebKit2GtkFullBridgeConformanceAndZeroTcpPorts()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            output.WriteLine("Skipping live GTK/WebKit2GTK conformance: neither DISPLAY nor WAYLAND_DISPLAY is set (run under xvfb-run -a).");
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

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Add", (args, _) =>
        {
            var sum = args[0].GetInt32() + args[1].GetInt32();
            return ValueTask.FromResult(JsonSerializer.SerializeToElement(sum, CailsProtocolJsonContext.Default.Int32));
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Ping", (args, _) =>
            ValueTask.FromResult(JsonSerializer.SerializeToElement(args[0].GetInt32(), CailsProtocolJsonContext.Default.Int32))));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Fail", (_, _) =>
            ValueTask.FromException<JsonElement>(new CailsException("ERR_DEMO", "Simulated typed error"))));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Slow", async (_, ctx) =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ctx.CancellationToken).ConfigureAwait(false);
                return JsonSerializer.SerializeToElement(1, CailsProtocolJsonContext.Default.Int32);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Exchange(ref serverSawCancellation, 1);
                throw;
            }
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateStream("Math", "Range", (args, ctx) =>
            ProduceRangeAsync(args[0].GetInt32(), ctx.CancellationToken)));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Blob", "Create", (_, _) =>
        {
            var ticket = blobStore.Register(blobPayload, "application/octet-stream", consumeOnce: true);
            return ValueTask.FromResult(JsonSerializer.SerializeToElement(ticket.Path, CailsProtocolJsonContext.Default.String));
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Conformance", "Report", (args, _) =>
        {
            var json = args[0].GetString() ?? "{}";
            reportTcs.TrySetResult(json);
            return ValueTask.FromResult(JsonSerializer.SerializeToElement(true, CailsProtocolJsonContext.Default.Boolean));
        }));

        var listeningPortsWhileActive = -1;
        var framelessWindowVerified = false;

        app.OnReady(async ct =>
        {
            // Verify secondary window + main window + frameless CSD window lifecycle on real GTK 3 + WebKit2GTK 4.1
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

            // Inspect /proc/net/tcp* while live WebKit2GTK windows are active.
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
        output.WriteLine($"WebKit2GTK Conformance Report: {reportJson}");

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
        output.WriteLine($"Linux WebKit2GTK median small-payload RPC latency: {medianLatencyMs:F3} ms");
        Assert.True(medianLatencyMs < 15.0, $"Expected low in-memory RPC latency, got {medianLatencyMs:F3} ms.");
    }

    private static async IAsyncEnumerable<JsonElement> ProduceRangeAsync(
        int count,
        [EnumeratorCancellation] CancellationToken ct)
    {
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            yield return JsonSerializer.SerializeToElement(i, CailsProtocolJsonContext.Default.Int32);
            if ((i & 31) == 31)
            {
                await Task.Yield();
            }
        }
    }
}
