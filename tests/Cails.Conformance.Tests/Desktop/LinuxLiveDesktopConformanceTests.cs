using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Conformance.Tests.Harness;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.DependencyInjection;
using Cails.Core.Desktop;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Linux.Hosting;
using Cails.Platform.Linux.Services;
using Cails.Platform.Linux.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Conformance.Tests.Desktop;

[Collection("LinuxGtk")]
public sealed class LinuxLiveDesktopConformanceTests(ITestOutputHelper output)
{
    private const string UnicodeSample = "Hello 🌍 こんにちは 🚀";

    private const string PythonSniWatcherScript = """
import sys
import gi
gi.require_version('Gio', '2.0')
from gi.repository import Gio, GLib

XML = '''
<node>
  <interface name='org.kde.StatusNotifierWatcher'>
    <method name='RegisterStatusNotifierItem'>
      <arg type='s' name='service' direction='in'/>
    </method>
  </interface>
</node>
'''

loop = GLib.MainLoop()

def on_method(conn, sender, path, iface, method, params, inv):
    if method == 'RegisterStatusNotifierItem':
        item_path = params.unpack()[0]
        inv.return_value(None)
        def trigger_activate():
            conn.call(
                sender,
                item_path if item_path.startswith('/') else '/StatusNotifierItem',
                'org.kde.StatusNotifierItem',
                'Activate',
                GLib.Variant('(ii)', (0, 0)),
                None,
                Gio.DBusCallFlags.NONE,
                1500,
                None,
                None)
            return False
        GLib.timeout_add(80, trigger_activate)
    else:
        inv.return_value(None)

def on_bus_acquired(conn, name):
    node = Gio.DBusNodeInfo.new_for_xml(XML)
    conn.register_object('/StatusNotifierWatcher', node.interfaces[0], on_method, None, None)

def on_name_acquired(conn, name):
    print('WATCHER_READY', flush=True)

Gio.bus_own_name(
    Gio.BusType.SESSION,
    'org.kde.StatusNotifierWatcher',
    Gio.BusNameOwnerFlags.NONE,
    on_bus_acquired,
    on_name_acquired,
    None)
loop.run()
""";

    [Fact]
    public async Task LiveLinuxGtk3MenusDialogsTrayClipboardScreensThemeAndFileDrop()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            output.WriteLine("Skipping live GTK desktop test: DISPLAY/WAYLAND_DISPLAY not set.");
            return;
        }

        Process? watcherProc = null;
        var hasDbus = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS"));
        if (hasDbus)
        {
            watcherProc = await StartSniWatcherAsync();
        }

        try
        {
            var jsReadyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var reportTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var trayClickedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var themeEventTcs = new TaskCompletionSource<WindowTheme>(TaskCreationOptions.RunContinuationsAsynchronously);
            var fileDropCsTcs = new TaskCompletionSource<FilesDroppedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);

            var assets = CreateDesktopAssets();
            var linuxHost = new LinuxPlatformHost();
            linuxHost.ThemeChanged += (_, e) => themeEventTcs.TrySetResult(e.Theme);

            var builder = CailsApp.CreateBuilder();
            builder.UsePlatform(linuxHost);
            builder.Services.AddCailsBridge(assets);
            await using var app = builder.Build();

            _ = app.Services.GetRequiredService<IBridgeHost>();
            var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();

            registry.Register(DelegateServiceMethodInvoker.CreateUnary("DesktopTest", "JsReady", (_, _) =>
            {
                jsReadyTcs.TrySetResult();
                return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeBool(true));
            }));

            registry.Register(DelegateServiceMethodInvoker.CreateUnary("DesktopTest", "Report", (req, _) =>
            {
                reportTcs.TrySetResult(DesktopProtoCodecs.DecodeString(req.Span));
                return ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeBool(true));
            }));

            var menuClicks = 0;
            var nativeMenuItems = 0;
            var menuDisabledBlocked = false;
            var chooserFilterCount = 0;
            var messageDialogConfirmed = false;
            var sniRegistered = false;
            var trayActiveAfterDispose = true;
            string? gtkClipRead = null;
            string? gtkClipAfterClear = "not-cleared";
            var screenCount = 0;
            var primaryWidth = 0;

            app.OnReady(async ct =>
            {
                try
                {
                    var win = (LinuxWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("Linux Desktop")
                    {
                        Width = 640,
                        Height = 480,
                        EnableFileDrop = true,
                        InitialUri = new Uri("cails://app/desktop.html"),
                    }, "main", ct).ConfigureAwait(false);
                    win.FilesDropped += (_, e) => fileDropCsTcs.TrySetResult(e);

                    // 1. Live GTK 3 MenuBar + GtkAccelGroup + dynamic enable/check + context menu popup
                    var menu = MenuBuilder.Create()
                        .Submenu("File", sub => sub
                            .Item("Save", "CmdOrCtrl+S", () => menuClicks++, id: "file.save")
                            .Checkbox("Auto Save", false, _ => { }, id: "file.auto")
                            .Separator(), id: "file")
                        .Build();
                    app.Menus.SetApplicationMenu(menu);
                    var linuxMenu = (LinuxMenuService)app.Menus;
                    nativeMenuItems = linuxMenu.NativeItemCount;
                    Assert.True(app.Menus.TryInvokeItem("file.save"));
                    app.Menus.SetItemEnabled("file.save", false);
                    menuDisabledBlocked = !app.Menus.TryInvokeItem("file.save");
                    app.Menus.SetItemChecked("file.auto", true);
                    app.Menus.ShowContextMenu(win, MenuBuilder.Create().Item("Ping", () => { }, id: "ctx.ping").Build(), 20, 20);

                    // 2. Live GtkFileChooserNative filter count & GtkMessageDialog creation/dismissal
                    await app.Dispatcher.InvokeAsync(() =>
                    {
                        chooserFilterCount = LinuxDialogService.InspectFileChooserFilterCount(
                            new OpenFileDialogOptions(
                                Title: "Open Media",
                                Filters:
                                [
                                    new FileDialogFilter("Images", ["png", "jpg"]),
                                    new FileDialogFilter("Docs", ["pdf"]),
                                ]),
                            win);
                        messageDialogConfirmed = LinuxDialogService.CreateAndDismissMessageDialogForTest(
                            new MessageDialogOptions("Confirm", "Proceed?", MessageDialogKind.Question, MessageDialogButtons.OkCancel),
                            gtkResponseId: -5,
                            win);
                    }, ct).ConfigureAwait(false);

                    // 3. Live GIO D-Bus StatusNotifierItem registration + Activate click callback
                    if (hasDbus)
                    {
                        var tray = (LinuxTrayHandle)app.Tray.Create(new TrayOptions("Cails SNI", ReadOnlyMemory<byte>.Empty));
                        tray.Clicked += (_, _) => trayClickedTcs.TrySetResult();
                        sniRegistered = tray.IsRegisteredWithWatcher;
                        tray.SetTooltip("Cails SNI Updated");
                        await trayClickedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false);
                        tray.Dispose();
                        trayActiveAfterDispose = app.Tray.HasActiveIcon;
                    }

                    // 4. Live X11 GtkClipboard UTF-8 / emoji / CJK round-trip
                    await app.Clipboard.SetTextAsync(UnicodeSample, ct).ConfigureAwait(false);
                    gtkClipRead = await app.Clipboard.GetTextAsync(ct).ConfigureAwait(false);
                    await app.Clipboard.ClearAsync(ct).ConfigureAwait(false);
                    gtkClipAfterClear = await app.Clipboard.GetTextAsync(ct).ConfigureAwait(false);

                    // 5. Live GdkMonitor enumeration
                    var screens = app.Screens.GetAll();
                    screenCount = screens.Count;
                    primaryWidth = app.Screens.GetPrimary().Bounds.Width;

                    // 6 & 7. Wait for WebKit2GTK page, then trigger live GTK theme switch + native URI file drop
                    await jsReadyTcs.Task.WaitAsync(TimeSpan.FromSeconds(15), ct).ConfigureAwait(false);
                    await app.Dispatcher.InvokeAsync(() =>
                    {
                        linuxHost.SetPreferDarkThemeForTest(true);
                        win.SimulateNativeFileDrop(
                            "file:///tmp/hello%20world.txt\r\nfile:///tmp/%E6%97%A5%E6%9C%AC.png\r\n",
                            42.5,
                            88.0);
                    }, ct).ConfigureAwait(false);

                    _ = await reportTcs.Task.WaitAsync(TimeSpan.FromSeconds(15), ct).ConfigureAwait(false);
                }
                finally
                {
                    app.Quit(0);
                }
            });

            using var runCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var exitCode = await app.RunAsync(runCts.Token);

            Assert.Equal(0, exitCode);
            Assert.Equal(1, menuClicks);
            Assert.True(nativeMenuItems >= 2);
            Assert.True(menuDisabledBlocked);
            Assert.Equal(2, chooserFilterCount);
            Assert.True(messageDialogConfirmed);
            if (hasDbus)
            {
                Assert.True(sniRegistered, "Expected live GIO SNI handle to register with StatusNotifierWatcher.");
                Assert.True(trayClickedTcs.Task.IsCompletedSuccessfully);
                Assert.False(trayActiveAfterDispose);
            }

            Assert.Equal(UnicodeSample, gtkClipRead);
            Assert.Null(gtkClipAfterClear);
            Assert.True(screenCount >= 1);
            Assert.True(primaryWidth > 0);
            Assert.Equal(WindowTheme.Dark, await themeEventTcs.Task.WaitAsync(TimeSpan.FromSeconds(2)));

            var dropped = await fileDropCsTcs.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(["/tmp/hello world.txt", "/tmp/日本.png"], dropped.Paths);
            Assert.Equal(42.5, dropped.X);
            Assert.Equal(88.0, dropped.Y);

            var reportJson = await reportTcs.Task;
            output.WriteLine($"Live Linux Desktop Report: {reportJson}");
            using var doc = JsonDocument.Parse(reportJson);
            var root = doc.RootElement;
            Assert.Equal(string.Empty, root.GetProperty("failure").GetString());
            Assert.Equal(UnicodeSample, root.GetProperty("jsClipboard").GetString());
            Assert.True(root.GetProperty("jsPrimaryWidth").GetInt32() > 0);
            Assert.Equal("dark", root.GetProperty("jsTheme").GetString());
            Assert.Equal("/tmp/hello world.txt", root.GetProperty("jsDroppedPaths")[0].GetString());
            Assert.Equal("/tmp/日本.png", root.GetProperty("jsDroppedPaths")[1].GetString());
            Assert.Equal(42.5, root.GetProperty("jsDropX").GetDouble());
            Assert.Equal(88.0, root.GetProperty("jsDropY").GetDouble());
        }
        finally
        {
            if (watcherProc is not null)
            {
                try { watcherProc.Kill(entireProcessTree: true); } catch { /* best effort */ }
                watcherProc.Dispose();
            }
        }
    }

    private static async Task<Process> StartSniWatcherAsync()
    {
        var psi = new ProcessStartInfo("python3")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("-u");
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add(PythonSniWatcherScript);
        var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch python3 SNI watcher.");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var line = await proc.StandardOutput.ReadLineAsync(cts.Token).ConfigureAwait(false);
        if (!string.Equals(line?.Trim(), "WATCHER_READY", StringComparison.Ordinal))
        {
            var err = await proc.StandardError.ReadToEndAsync(cts.Token).ConfigureAwait(false);
            throw new InvalidOperationException($"SNI watcher failed to start: stdout='{line}', stderr='{err}'");
        }

        return proc;
    }

    private static InMemoryAssetProvider CreateDesktopAssets() => new(new Dictionary<string, AssetEntry>
    {
        ["/desktop.html"] = new(Encoding.UTF8.GetBytes("""
            <!doctype html>
            <html>
              <head><meta charset="utf-8"><title>Desktop Conformance</title></head>
              <body>
                <script type="module" src="/desktop.mjs"></script>
              </body>
            </html>
            """), "text/html; charset=utf-8"),

        ["/desktop.mjs"] = new(Encoding.UTF8.GetBytes("""
            function readStr(r) {
              let v = ""; let t = r.nextTag();
              while (t) { if (t[0] === 1) v = r.readString(); else r.skipField(t[1]); t = r.nextTag(); }
              return v;
            }
            function readPrimaryWidth(r) {
              let width = 0; let t = r.nextTag();
              while (t) {
                if (t[0] === 2) {
                  const sub = r.readSubReader(); let st = sub.nextTag();
                  while (st) { if (st[0] === 3) width = sub.readInt32(); else sub.skipField(st[1]); st = sub.nextTag(); }
                } else r.skipField(t[1]);
                t = r.nextTag();
              }
              return width;
            }
            function readDrop(r) {
              const paths = []; let x = 0; let y = 0; let t = r.nextTag();
              while (t) {
                if (t[0] === 1) paths.push(r.readString());
                else if (t[0] === 2) x = r.readDouble();
                else if (t[0] === 3) y = r.readDouble();
                else r.skipField(t[1]);
                t = r.nextTag();
              }
              return { paths, x, y };
            }

            async function run() {
              const { ProtoWriter } = window.__cails;
              const report = {
                jsClipboard: "",
                jsPrimaryWidth: 0,
                jsTheme: "",
                jsDroppedPaths: [],
                jsDropX: 0,
                jsDropY: 0,
                failure: ""
              };
              try {
                let gotTheme = false;
                let gotDrop = false;
                const done = new Promise((resolve, reject) => {
                  const timer = setTimeout(() => reject(new Error("Timed out waiting for theme/drop events")), 12000);
                  const maybeFinish = () => {
                    if (gotTheme && gotDrop) {
                      clearTimeout(timer);
                      resolve();
                    }
                  };
                  window.__cails.mediator.subscribe("cails:theme-changed", readStr, (theme) => {
                    report.jsTheme = theme;
                    gotTheme = true;
                    maybeFinish();
                  });
                  window.__cails.mediator.subscribe("cails:file-drop", readDrop, (p) => {
                    report.jsDroppedPaths = p.paths;
                    report.jsDropX = p.x;
                    report.jsDropY = p.y;
                    gotDrop = true;
                    maybeFinish();
                  });
                });

                await window.__cails.unary("/__cails.window/SetTitle", new ProtoWriter().writeStringField(1, "JS Updated Title").finish(), () => undefined);
                await window.__cails.unary("/__cails.clipboard/SetText", new ProtoWriter().writeStringField(1, "Hello 🌍 こんにちは 🚀").finish(), () => undefined);
                report.jsClipboard = await window.__cails.unary("/__cails.clipboard/GetText", new Uint8Array(), readStr);
                report.jsPrimaryWidth = await window.__cails.unary("/__cails.screen/GetPrimary", new Uint8Array(), readPrimaryWidth);

                await window.__cails.unary("/DesktopTest/JsReady", new Uint8Array(), () => true);
                await done;
              } catch (err) {
                report.failure = String(err && err.stack ? err.stack : err);
              }
              await window.__cails.unary("/DesktopTest/Report", new ProtoWriter().writeStringField(1, JSON.stringify(report)).finish(), () => true);
            }
            run();
            """), "text/javascript; charset=utf-8"),
    });
}
