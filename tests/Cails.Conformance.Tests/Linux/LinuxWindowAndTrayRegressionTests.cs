using System.Collections.Concurrent;
using System.Text;
using Cails.Conformance.Tests.Harness;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Linux.Diagnostics;
using Cails.Platform.Linux.Hosting;
using Cails.Platform.Linux.Services;
using Cails.Platform.Linux.Windowing;
using Xunit;

namespace Cails.Conformance.Tests.Linux;

[Collection("LinuxGtk")]
public sealed class LinuxWindowAndTrayRegressionTests
{
    private static readonly byte[] OneByOnePng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

    [LinuxDisplayFact]
    public async Task MultiWindowSchemeRoutingCloseCancellationVirtualDisplayAndTrayIconMenuWork()
    {
        var seenRoutes = new ConcurrentBag<(string WindowId, string Path)>();
        var closeBlockedOnce = false;
        var closeCompleted = false;
        var virtualXDetected = false;
        var trayHadNativeObject = false;

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new LinuxPlatformHost());
        await using var app = builder.Build();

        app.OnReady(async ct =>
        {
            try
            {
                virtualXDetected = LinuxGpuCompatibility.IsVirtualXDisplay(Environment.GetEnvironmentVariable("DISPLAY"));

                var w1 = (LinuxWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("WinOne")
                {
                    Width = 320,
                    Height = 240,
                }, "win-one", ct).ConfigureAwait(false);
                var w2 = (LinuxWindowHandle)await app.Windows.CreateAsync(new WindowOptions("WinTwo")
                {
                    Width = 320,
                    Height = 240,
                }, "win-two", ct).ConfigureAwait(false);

                var bothLoaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                void Attach(LinuxWindowHandle win)
                {
                    win.WebView.AssetRequestReceived += (_, e) =>
                    {
                        seenRoutes.Add((e.WindowId, e.Request.Uri.AbsolutePath));
                        e.Response = new WebViewAssetResponse(
                            200,
                            "text/html; charset=utf-8",
                            Encoding.UTF8.GetBytes($"<!doctype html><html><body>{e.WindowId}</body></html>"));
                        if (seenRoutes.Any(x => x.WindowId == "win-one" && x.Path == "/one.html")
                            && seenRoutes.Any(x => x.WindowId == "win-two" && x.Path == "/two.html"))
                        {
                            bothLoaded.TrySetResult();
                        }
                    };
                }

                Attach(w1);
                Attach(w2);

                await app.Dispatcher.InvokeAsync(() =>
                {
                    w1.WebView.Navigate(new Uri("cails://app/one.html"));
                    w2.WebView.Navigate(new Uri("cails://app/two.html"));
                }, ct).ConfigureAwait(false);

                await bothLoaded.Task.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);

                // Programmatic Close() must honor Closing cancellation before destroying the GTK window.
                var allowClose = false;
                w2.Closing += (_, e) =>
                {
                    if (!allowClose) { e.Cancel = true; closeBlockedOnce = true; }
                };
                w2.Closed += (_, _) => closeCompleted = true;

                await app.Dispatcher.InvokeAsync(() =>
                {
                    w2.Close();
                    Assert.False(closeCompleted);
                    allowClose = true;
                    w2.Close();
                }, ct).ConfigureAwait(false);

                // Custom PNG icon + popup menu attachment on LinuxTrayHandle.
                var tray = (LinuxTrayHandle)app.Tray.Create(new TrayOptions("IconTray", OneByOnePng));
                trayHadNativeObject = tray.HasNativeObject;
                tray.SetIcon(OneByOnePng);
                tray.SetMenu(MenuBuilder.Create().Item("Show", () => { }, id: "tray.show").Build());
                Assert.NotNull(tray.CurrentMenu);
                tray.Dispose();
            }
            finally
            {
                app.Quit(0);
            }
        });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var exitCode = await app.RunAsync(cts.Token);

        Assert.Equal(0, exitCode);
        Assert.Contains(seenRoutes, x => x.WindowId == "win-one" && x.Path == "/one.html");
        Assert.Contains(seenRoutes, x => x.WindowId == "win-two" && x.Path == "/two.html");
        Assert.True(closeBlockedOnce);
        Assert.True(closeCompleted);
        Assert.True(trayHadNativeObject);
        if (LinuxGpuCompatibility.ShouldDisableDmabufRenderer())
        {
            Assert.True(virtualXDetected || Environment.GetEnvironmentVariable("CI") == "true" || !Directory.Exists("/dev/dri"));
        }
    }
}
