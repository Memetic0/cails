using System.Text.Json;
using Cails.Conformance.Tests.Harness;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.DependencyInjection;
using Cails.Core.Desktop;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.MacOS.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Conformance.Tests.MacOS;

/// <summary>
/// Live macOS WKWebView + AppKit conformance suite verifying window lifecycle, ARC teardown,
/// custom <c>cails://</c> scheme handling, binary gRPC bridge, and UI-thread marshaling on macOS runners.
/// </summary>
public sealed class MacOSWKWebViewConformanceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task LiveMacOSWKWebViewExecutesBinaryGrpcAndMarshalsDesktopServicesSafely()
    {
        if (!OperatingSystem.IsMacOS()) { return; }

        var reportTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var assets = ConformanceAssets.CreateProvider();

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MacOSPlatformHost());
        builder.Services.AddCailsBridge(assets);
        await using var app = builder.Build();

        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Math", "Add", (req, _) =>
        {
            var r = new ProtoReader(req.Span);
            int a = 0, b = 0;
            while (r.TryReadTag(out var f, out var wt))
            {
                if (f == 1) { a = r.ReadInt32(); }
                else if (f == 2) { b = r.ReadInt32(); }
                else { r.SkipField(wt); }
            }

            var w = new ProtoWriter(8);
            w.WriteInt32Field(1, a + b);
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(w.ToArray());
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Conformance", "Report", (req, _) =>
        {
            reportTcs.TrySetResult(DesktopProtoCodecs.DecodeString(req.Span));
            return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeBool(true));
        }));

        IReadOnlyList<ScreenInfo>? screensFromThreadPool = null;
        app.OnReady(async ct =>
        {
            // Verify off-main-thread desktop service marshaling.
            screensFromThreadPool = await Task.Run(() => app.Platform.Screens.GetAll(), ct).ConfigureAwait(false);
            await Task.Run(() => app.Platform.Menus.SetApplicationMenu(
                new MenuDefinition([new MenuItemDefinition("app", "App", Submenu: [new MenuItemDefinition("about", "About")])])), ct).ConfigureAwait(false);

            var secondary = await app.Windows.CreateAsync(new WindowOptions("Secondary")
            {
                Width = 400,
                Height = 300,
                InitialUri = new Uri("cails://app/secondary.html"),
            }, "secondary", ct).ConfigureAwait(false);

            var main = await app.Windows.CreateMainAsync(new WindowOptions("macOS Conformance")
            {
                Width = 640,
                Height = 480,
                InitialUri = new Uri("cails://app/index.html"),
            }, "main", ct).ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));
            try
            {
                _ = await reportTcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            finally
            {
                secondary.Close();
                main.Close();
                app.Quit(0);
            }
        });

        using var runCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var exitCode = await app.RunAsync(runCts.Token);

        Assert.Equal(0, exitCode);
        Assert.NotNull(screensFromThreadPool);
        Assert.True(reportTcs.Task.IsCompletedSuccessfully, "macOS WKWebView conformance script did not report within timeout.");
        var reportJson = await reportTcs.Task;
        output.WriteLine($"macOS WKWebView Report: {reportJson}");
        using var doc = JsonDocument.Parse(reportJson);
        Assert.Equal("cails://app", doc.RootElement.GetProperty("origin").GetString());
        Assert.Equal(42, doc.RootElement.GetProperty("unarySum").GetInt32());
    }
}
