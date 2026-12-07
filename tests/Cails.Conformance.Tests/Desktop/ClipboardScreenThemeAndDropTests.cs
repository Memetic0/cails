using System.Text;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Conformance.Tests.Harness;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Desktop;
using Cails.Core.Hosting;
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
    public async Task MockClipboardRoundTripsUnicodeEmojiAndCjk()
    {
        await using var mockHost = new MockPlatformHost();
        await mockHost.Clipboard.SetTextAsync(UnicodeSample);
        Assert.Equal(UnicodeSample, await mockHost.Clipboard.GetTextAsync());
        await mockHost.Clipboard.ClearAsync();
        Assert.Null(await mockHost.Clipboard.GetTextAsync());
    }

    [WindowsOnlyFact]
    public async Task WindowsClipboardRoundTripsUnicodeEmojiAndCjk()
    {
        var winClipboard = new WindowsClipboardService();
        await winClipboard.SetTextAsync(UnicodeSample);
        Assert.Equal(UnicodeSample, await winClipboard.GetTextAsync());
        await winClipboard.ClearAsync();
        Assert.Null(await winClipboard.GetTextAsync());
    }

    [MacOSOnlyFact]
    public async Task MacOSClipboardRoundTripsUnicodeEmojiAndCjk()
    {
        var macClipboard = new MacOSClipboardService();
        await macClipboard.SetTextAsync(UnicodeSample);
        Assert.Equal(UnicodeSample, await macClipboard.GetTextAsync());
        await macClipboard.ClearAsync();
        Assert.Null(await macClipboard.GetTextAsync());
    }

    [Fact]
    public void MockScreenServiceReturnsValidPrimaryAndMonitorList()
    {
        var mockScreens = new MockPlatformHost().Screens;
        var all = mockScreens.GetAll();
        Assert.NotEmpty(all);
        var primary = mockScreens.GetPrimary();
        Assert.True(primary.IsPrimary);
        Assert.True(primary.Bounds.Width > 0 && primary.Bounds.Height > 0);
        Assert.True(primary.WorkArea.Width > 0 && primary.WorkArea.Height > 0);
        Assert.True(primary.ScaleFactor >= 1.0);
    }

    [WindowsOnlyFact]
    public void WindowsScreenServiceReturnsValidPrimaryAndMonitorList()
    {
        var winScreens = new WindowsScreenService();
        var primary = winScreens.GetPrimary();
        Assert.True(primary.IsPrimary && primary.Bounds.Width > 0 && primary.ScaleFactor >= 1.0);
    }

    [MacOSOnlyFact]
    public void MacOSScreenServiceReturnsValidPrimaryAndMonitorList()
    {
        var macScreens = new MacOSScreenService();
        var primary = macScreens.GetPrimary();
        Assert.True(primary.IsPrimary && primary.Bounds.Width > 0 && primary.ScaleFactor >= 1.0);
    }

    [Fact]
    public async Task OffOsClipboardAndScreenServicesThrowPlatformNotSupportedException()
    {
        if (!OperatingSystem.IsWindows())
        {
            var winClip = new WindowsClipboardService();
            await Assert.ThrowsAsync<PlatformNotSupportedException>(() => winClip.GetTextAsync().AsTask());
            await Assert.ThrowsAsync<PlatformNotSupportedException>(() => winClip.SetTextAsync("x").AsTask());
            Assert.Throws<PlatformNotSupportedException>(() => new WindowsScreenService().GetAll());
        }

        if (!OperatingSystem.IsMacOS())
        {
            var macClip = new MacOSClipboardService();
            await Assert.ThrowsAsync<PlatformNotSupportedException>(() => macClip.GetTextAsync().AsTask());
            await Assert.ThrowsAsync<PlatformNotSupportedException>(() => macClip.SetTextAsync("x").AsTask());
            Assert.Throws<PlatformNotSupportedException>(() => new MacOSScreenService().GetAll());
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
    public async Task DesktopBuiltInBinaryGrpcAndMediatorForwardingWorkEndToEnd()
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
        GrpcEnvelopePayload? observedThemeEnv = null;
        GrpcEnvelopePayload? observedDropEnv = null;
        string? clipboardRoundTrip = null;
        var openDialogPaths = new List<string>();
        string? saveDialogPath = null;
        var msgConfirmed = false;
        var primaryScreenId = string.Empty;
        string? updatedTitle = null;
        var dragCount = 0;

        app.OnReady(async ct =>
        {
            var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("Initial"), "main", ct).ConfigureAwait(false);
            win.FilesDropped += (_, e) => droppedInCs = e.Paths;

            var ctx = new CallContext("call-1", "main", new Uri("cails://app/"), app.Services, ct);

            // Built-in __cails.window binary gRPC calls
            Assert.True(registry.TryGet("__cails.window", "SetTitle", out var setTitle));
            await setTitle!.InvokeAsync(DesktopProtoCodecs.EncodeString("Desktop Title"), ctx).ConfigureAwait(false);
            Assert.True(registry.TryGet("__cails.window", "StartDrag", out var startDrag));
            await startDrag!.InvokeAsync(ReadOnlyMemory<byte>.Empty, ctx).ConfigureAwait(false);
            Assert.True(registry.TryGet("__cails.window", "SetAlwaysOnTop", out var setOnTop));
            await setOnTop!.InvokeAsync(DesktopProtoCodecs.EncodeBool(true), ctx).ConfigureAwait(false);
            updatedTitle = win.Title;
            dragCount = win.DragMoveCount;

            // Built-in __cails.dialog binary gRPC calls
            Assert.True(registry.TryGet("__cails.dialog", "OpenFile", out var openFile));
            var openReq = new ProtoWriter(32);
            openReq.WriteStringField(1, "Open");
            openReq.WriteBoolField(3, true);
            var openRes = await openFile!.InvokeAsync(openReq.WrittenMemory, ctx).ConfigureAwait(false);
            var or = new ProtoReader(openRes.Span);
            while (or.TryReadTag(out var f, out var wt)) { if (f == 1) { openDialogPaths.Add(or.ReadString()); } else { or.SkipField(wt); } }

            Assert.True(registry.TryGet("__cails.dialog", "SaveFile", out var saveFile));
            var saveReq = new ProtoWriter(32);
            saveReq.WriteStringField(3, "out.txt");
            var saveRes = await saveFile!.InvokeAsync(saveReq.WrittenMemory, ctx).ConfigureAwait(false);
            saveDialogPath = DesktopProtoCodecs.DecodeString(saveRes.Span);

            Assert.True(registry.TryGet("__cails.dialog", "Message", out var msgDlg));
            var msgReq = new ProtoWriter(32);
            msgReq.WriteStringField(1, "Hi");
            msgReq.WriteStringField(2, "Confirm?");
            var msgRes = await msgDlg!.InvokeAsync(msgReq.WrittenMemory, ctx).ConfigureAwait(false);
            msgConfirmed = DesktopProtoCodecs.DecodeBool(msgRes.Span);

            // Built-in __cails.clipboard binary gRPC calls
            Assert.True(registry.TryGet("__cails.clipboard", "SetText", out var setClip));
            Assert.True(registry.TryGet("__cails.clipboard", "GetText", out var getClip));
            await setClip!.InvokeAsync(DesktopProtoCodecs.EncodeString(UnicodeSample), ctx).ConfigureAwait(false);
            var clipRes = await getClip!.InvokeAsync(ReadOnlyMemory<byte>.Empty, ctx).ConfigureAwait(false);
            clipboardRoundTrip = DesktopProtoCodecs.DecodeString(clipRes.Span);

            // Built-in __cails.screen binary gRPC calls
            Assert.True(registry.TryGet("__cails.screen", "GetPrimary", out var getPrimary));
            var screenRes = await getPrimary!.InvokeAsync(ReadOnlyMemory<byte>.Empty, ctx).ConfigureAwait(false);
            var sr = new ProtoReader(screenRes.Span);
            if (sr.TryReadTag(out var sf, out _) && sf == 1) { primaryScreenId = sr.ReadString(); }

            // Forward OS theme change & OS file drop through Mediator -> binary gRPC Notification frames
            platform.SimulateThemeChange(WindowTheme.Light);
            await win.SimulateFileDropAsync(["/tmp/file 1.txt", "/tmp/doc.pdf"], 12.5, 34.0, ct).ConfigureAwait(false);
            await Task.Delay(40, ct).ConfigureAwait(false);

            var decoded = win.MockWebView.SentMessagesToJs.Select(GrpcEnvelopeCodec.Deserialize).ToList();
            observedThemeEnv = decoded.FirstOrDefault(static e => e.Kind == GrpcWireKind.Notification && e.Path == "cails:theme-changed");
            observedDropEnv = decoded.FirstOrDefault(static e => e.Kind == GrpcWireKind.Notification && e.Path == "cails:file-drop");
            app.Quit(0);
        });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var exitCode = await app.RunAsync(cts.Token);

        Assert.Equal(0, exitCode);
        Assert.Equal("Desktop Title", updatedTitle);
        Assert.Equal(1, dragCount);
        Assert.Equal(["/tmp/a.txt", "/tmp/b.txt"], openDialogPaths);
        Assert.Equal("/tmp/out.txt", saveDialogPath);
        Assert.True(msgConfirmed);
        Assert.Equal(UnicodeSample, clipboardRoundTrip);
        Assert.False(string.IsNullOrWhiteSpace(primaryScreenId));
        Assert.Equal(["/tmp/file 1.txt", "/tmp/doc.pdf"], droppedInCs);
        Assert.NotNull(observedThemeEnv);
        Assert.Equal("light", DesktopProtoCodecs.DecodeString(observedThemeEnv!.UnpackMessageBytes().Span));
        Assert.NotNull(observedDropEnv);
        var dr = new ProtoReader(observedDropEnv!.UnpackMessageBytes().Span);
        Assert.True(dr.TryReadTag(out var df, out _) && df == 1);
        Assert.Equal("/tmp/file 1.txt", dr.ReadString());
    }
}
