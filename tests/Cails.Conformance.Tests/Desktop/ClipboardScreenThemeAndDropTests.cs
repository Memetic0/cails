using System.Text;
using System.Text.Json;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Desktop.Serialization;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.MacOS.Services;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Cails.Platform.Windows.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Conformance.Tests.Desktop;

public sealed class ClipboardScreenThemeAndDropTests
{
    private const string UnicodeSample = "Hello 🌍 こんにちは 🚀 Привет";

    [Fact]
    public async Task ClipboardRoundTripsUnicodeEmojiAndCjkAcrossMockWindowsAndMacOS()
    {
        await using var mockHost = new MockPlatformHost();
        await mockHost.Clipboard.SetTextAsync(UnicodeSample);
        Assert.Equal(UnicodeSample, await mockHost.Clipboard.GetTextAsync());
        await mockHost.Clipboard.ClearAsync();
        Assert.Null(await mockHost.Clipboard.GetTextAsync());

        var winClipboard = new WindowsClipboardService();
        await winClipboard.SetTextAsync(UnicodeSample);
        Assert.Equal(UnicodeSample, await winClipboard.GetTextAsync());
        await winClipboard.ClearAsync();
        Assert.Null(await winClipboard.GetTextAsync());

        var macClipboard = new MacOSClipboardService();
        await macClipboard.SetTextAsync(UnicodeSample);
        Assert.Equal(UnicodeSample, await macClipboard.GetTextAsync());
        await macClipboard.ClearAsync();
        Assert.Null(await macClipboard.GetTextAsync());
    }

    [Fact]
    public void ScreenServicesReturnValidPrimaryAndMonitorListsAcrossBackends()
    {
        var mockScreens = new MockPlatformHost().Screens;
        var winScreens = new WindowsScreenService();
        var macScreens = new MacOSScreenService();

        foreach (var service in new[] { mockScreens, winScreens, macScreens })
        {
            var all = service.GetAll();
            Assert.NotEmpty(all);
            var primary = service.GetPrimary();
            Assert.True(primary.IsPrimary);
            Assert.True(primary.Bounds.Width > 0 && primary.Bounds.Height > 0);
            Assert.True(primary.WorkArea.Width > 0 && primary.WorkArea.Height > 0);
            Assert.True(primary.ScaleFactor >= 1.0);
        }
    }

    [Fact]
    public void FileDropUriParserDecodesRfc2483UriListsWithSpacesAndUtf8()
    {
        const string uriList =
            "# comment line\r\n" +
            "file:///tmp/hello%20world.txt\r\n" +
            "file://localhost/tmp/%E6%97%A5%E6%9C%AC.png\n" +
            "https://ignored.example/file.txt\n";

        var paths = FileDropUriParser.ParseUriList(uriList);
        Assert.Equal(["/tmp/hello world.txt", "/tmp/日本.png"], paths);
    }

    [Fact]
    public async Task DesktopBuiltInRpcsAndThemeAndFileDropForwardingWorkEndToEnd()
    {
        var assets = new InMemoryAssetProvider(new Dictionary<string, AssetEntry>
        {
            ["/index.html"] = new(Encoding.UTF8.GetBytes("<html></html>"), "text/html"),
        });

        var platform = new MockPlatformHost();
        platform.MockDialogs.NextOpenFileResult = ["/tmp/a.txt", "/tmp/b.txt"];
        platform.MockDialogs.NextSaveFileResult = "/tmp/out.txt";
        platform.MockDialogs.NextMessageResult = true;

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(platform);
        builder.Services.AddCailsBridge(assets);
        await using var app = builder.Build();

        _ = app.Services.GetRequiredService<IBridgeHost>();
        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();

        IReadOnlyList<string>? droppedInCs = null;
        string? observedThemeJs = null;
        string? observedDropJs = null;
        string? clipboardRoundTrip = null;
        string? openDialogJson = null;
        string? saveDialogPath = null;
        bool msgConfirmed = false;
        string? primaryScreenJson = null;
        string? updatedTitle = null;
        int dragCount = 0;

        app.OnReady(async ct =>
        {
            var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("Initial"), "main", ct).ConfigureAwait(false);
            win.FilesDropped += (_, e) => droppedInCs = e.Paths;

            var ctx = new CallContext("call-1", "main", new Uri("cails://app/"), app.Services, ct);

            // Built-in __cails.window RPCs
            Assert.True(registry.TryGet("__cails.window", "SetTitle", out var setTitle));
            await setTitle!.InvokeAsync(JsonDocument.Parse("""["Desktop Title"]""").RootElement, ctx).ConfigureAwait(false);
            Assert.True(registry.TryGet("__cails.window", "StartDrag", out var startDrag));
            await startDrag!.InvokeAsync(JsonDocument.Parse("[]").RootElement, ctx).ConfigureAwait(false);
            Assert.True(registry.TryGet("__cails.window", "SetAlwaysOnTop", out var setOnTop));
            await setOnTop!.InvokeAsync(JsonDocument.Parse("[true]").RootElement, ctx).ConfigureAwait(false);
            updatedTitle = win.Title;
            dragCount = win.DragMoveCount;

            // Built-in __cails.dialog RPCs
            Assert.True(registry.TryGet("__cails.dialog", "OpenFile", out var openFile));
            var openRes = await openFile!.InvokeAsync(JsonDocument.Parse("""[{"title":"Open","allowMultiple":true}]""").RootElement, ctx).ConfigureAwait(false);
            openDialogJson = openRes.GetRawText();

            Assert.True(registry.TryGet("__cails.dialog", "SaveFile", out var saveFile));
            var saveRes = await saveFile!.InvokeAsync(JsonDocument.Parse("""[{"defaultFileName":"out.txt"}]""").RootElement, ctx).ConfigureAwait(false);
            saveDialogPath = saveRes.GetString();

            Assert.True(registry.TryGet("__cails.dialog", "Message", out var msgDlg));
            var msgRes = await msgDlg!.InvokeAsync(JsonDocument.Parse("""[{"title":"Hi","message":"Confirm?"}]""").RootElement, ctx).ConfigureAwait(false);
            msgConfirmed = msgRes.GetBoolean();

            // Built-in __cails.clipboard RPCs
            Assert.True(registry.TryGet("__cails.clipboard", "SetText", out var setClip));
            Assert.True(registry.TryGet("__cails.clipboard", "GetText", out var getClip));
            var clipArg = JsonSerializer.SerializeToElement<IReadOnlyList<string>>([UnicodeSample], CailsDesktopJsonContext.Default.IReadOnlyListString);
            await setClip!.InvokeAsync(clipArg, ctx).ConfigureAwait(false);
            var clipRes = await getClip!.InvokeAsync(JsonDocument.Parse("[]").RootElement, ctx).ConfigureAwait(false);
            clipboardRoundTrip = clipRes.GetString();

            // Built-in __cails.screen RPCs
            Assert.True(registry.TryGet("__cails.screen", "GetPrimary", out var getPrimary));
            primaryScreenJson = (await getPrimary!.InvokeAsync(JsonDocument.Parse("[]").RootElement, ctx).ConfigureAwait(false)).GetRawText();

            // Forward OS theme change and OS file drop -> JS event bus
            platform.SimulateThemeChange(WindowTheme.Light);
            await win.SimulateFileDropAsync(["/tmp/file 1.txt", "/tmp/doc.pdf"], 12.5, 34.0, ct).ConfigureAwait(false);
            await Task.Delay(30, ct).ConfigureAwait(false);

            var messages = win.MockWebView.SentMessagesToJs;
            observedThemeJs = messages.FirstOrDefault(static s => s.Contains("cails:theme-changed", StringComparison.Ordinal));
            observedDropJs = messages.FirstOrDefault(static s => s.Contains("cails:file-drop", StringComparison.Ordinal));
            app.Quit(0);
        });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var exitCode = await app.RunAsync(cts.Token);

        Assert.Equal(0, exitCode);
        Assert.Equal("Desktop Title", updatedTitle);
        Assert.Equal(1, dragCount);
        Assert.Contains("/tmp/a.txt", openDialogJson);
        Assert.Equal("/tmp/out.txt", saveDialogPath);
        Assert.True(msgConfirmed);
        Assert.Equal(UnicodeSample, clipboardRoundTrip);
        Assert.Contains("isPrimary", primaryScreenJson, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["/tmp/file 1.txt", "/tmp/doc.pdf"], droppedInCs);
        Assert.NotNull(observedThemeJs);
        Assert.Contains("light", observedThemeJs, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(observedDropJs);
        Assert.Contains("/tmp/file 1.txt", observedDropJs, StringComparison.Ordinal);
    }
}
