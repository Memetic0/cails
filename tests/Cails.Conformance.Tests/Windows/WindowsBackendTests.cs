using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Windows.Dispatching;
using Cails.Platform.Windows.Hosting;
using Cails.Platform.Windows.Interop.Types;
using Cails.Platform.Windows.Services;
using Cails.Platform.Windows.WebView;
using Cails.Platform.Windows.Windowing;
using Xunit;

namespace Cails.Conformance.Tests.Windows;

public sealed class WindowsBackendTests
{
    [Fact]
    public void FramelessHitTesterClassifiesAllEdgesCornersAndClampsMaximizedBounds()
    {
        var rect = new Win32Rect { Left = 100, Top = 100, Right = 900, Bottom = 700 };
        const int border = 8;

        Assert.Equal(FramelessHitTester.HtTopLeft, FramelessHitTester.HitTest(rect, new Win32Point { X = 102, Y = 102 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtTopRight, FramelessHitTester.HitTest(rect, new Win32Point { X = 898, Y = 102 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtBottomLeft, FramelessHitTester.HitTest(rect, new Win32Point { X = 102, Y = 698 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtBottomRight, FramelessHitTester.HitTest(rect, new Win32Point { X = 898, Y = 698 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtLeft, FramelessHitTester.HitTest(rect, new Win32Point { X = 102, Y = 400 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtRight, FramelessHitTester.HitTest(rect, new Win32Point { X = 898, Y = 400 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtTop, FramelessHitTester.HitTest(rect, new Win32Point { X = 500, Y = 102 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtBottom, FramelessHitTester.HitTest(rect, new Win32Point { X = 500, Y = 698 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtClient, FramelessHitTester.HitTest(rect, new Win32Point { X = 500, Y = 400 }, border, 96u, resizable: true));
        Assert.Equal(FramelessHitTester.HtClient, FramelessHitTester.HitTest(rect, new Win32Point { X = 102, Y = 102 }, border, 96u, resizable: false));

        var clamped = FramelessHitTester.ClampMaximizedClientRect(
            new Win32Rect { Left = -8, Top = -8, Right = 1928, Bottom = 1088 },
            new WindowBounds(0, 0, 1920, 1040));
        Assert.Equal(0, clamped.Left);
        Assert.Equal(0, clamped.Top);
        Assert.Equal(1920, clamped.Right);
        Assert.Equal(1040, clamped.Bottom);
    }

    [Theory]
    [InlineData(96u, 1.0, 100, 100)]
    [InlineData(144u, 1.5, 100, 150)]
    [InlineData(192u, 2.0, 100, 200)]
    [InlineData(0u, 1.0, 100, 100)]
    public void DpiScaleCalculatorConvertsLogicalAndPhysicalPixels(uint dpi, double expectedScale, int logical, int expectedPhysical)
    {
        Assert.Equal(expectedScale, DpiScaleCalculator.ToScaleFactor(dpi));
        Assert.Equal(expectedPhysical, DpiScaleCalculator.LogicalToPhysical(logical, dpi));
        var scaled = DpiScaleCalculator.ScaleBounds(new WindowBounds(0, 0, logical, logical), 96u, dpi == 0 ? 96u : dpi);
        Assert.Equal(expectedPhysical, scaled.Width);
    }

    [Fact]
    public unsafe void ComMemoryStreamAdapterExposesWorkingUnmanagedIStreamVtable()
    {
        var payload = Encoding.UTF8.GetBytes("Hello Cails WebView2 COM IStream!");
        using var stream = new ComMemoryStreamAdapter(payload);

        var comPtr = stream.ComPointer;
        Assert.NotEqual(0, comPtr);
        Assert.Equal(1, stream.ReferenceCount);

        var vtbl = *(nint**)comPtr;
        var queryInterface = (delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)vtbl[0];
        var addRef = (delegate* unmanaged[Stdcall]<nint, uint>)vtbl[1];
        var release = (delegate* unmanaged[Stdcall]<nint, uint>)vtbl[2];
        var read = (delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)vtbl[3];
        var write = (delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)vtbl[4];
        var seek = (delegate* unmanaged[Stdcall]<nint, long, uint, ulong*, int>)vtbl[5];
        var setSize = (delegate* unmanaged[Stdcall]<nint, ulong, int>)vtbl[6];
        var copyTo = (delegate* unmanaged[Stdcall]<nint, nint, ulong, ulong*, ulong*, int>)vtbl[7];
        var commit = (delegate* unmanaged[Stdcall]<nint, uint, int>)vtbl[8];
        var revert = (delegate* unmanaged[Stdcall]<nint, int>)vtbl[9];
        var lockRegion = (delegate* unmanaged[Stdcall]<nint, ulong, ulong, uint, int>)vtbl[10];
        var unlockRegion = (delegate* unmanaged[Stdcall]<nint, ulong, ulong, uint, int>)vtbl[11];
        var stat = (delegate* unmanaged[Stdcall]<nint, Win32StatStg*, uint, int>)vtbl[12];
        var clone = (delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[13];

        var iidSeq = new Guid("0C733A30-2A1C-11CE-ADE5-00AA0044773D");
        var iidStream = new Guid("0000000C-0000-0000-C000-000000000046");
        nint queried = 0;
        Assert.Equal(0, queryInterface(comPtr, &iidSeq, &queried));
        Assert.Equal(comPtr, queried);
        Assert.Equal(1u, release(comPtr));

        Assert.Equal(0, queryInterface(comPtr, &iidStream, &queried));
        Assert.Equal(comPtr, queried);
        Assert.Equal(2, stream.ReferenceCount);
        Assert.Equal(3u, addRef(comPtr));
        Assert.Equal(2u, release(comPtr));
        Assert.Equal(1u, release(comPtr));

        Win32StatStg stg = default;
        Assert.Equal(0, stat(comPtr, &stg, 1)); // STATFLAG_NONAME
        Assert.Equal(2u, stg.Type); // STGTY_STREAM
        Assert.Equal((ulong)payload.Length, stg.CbSize);

        var buffer = new byte[64];
        uint bytesRead = 0;
        fixed (byte* bufPtr = buffer)
        {
            Assert.Equal(1, read(comPtr, bufPtr, 64, &bytesRead));
            Assert.Equal((uint)payload.Length, bytesRead);
            Assert.Equal("Hello Cails WebView2 COM IStream!", Encoding.UTF8.GetString(buffer, 0, (int)bytesRead));

            uint written = 0;
            Assert.Equal(unchecked((int)0x80030005), write(comPtr, bufPtr, 4, &written));
        }

        Assert.Equal(unchecked((int)0x80030005), setSize(comPtr, 10));
        Assert.Equal(0, commit(comPtr, 0));
        Assert.Equal(0, revert(comPtr));
        Assert.Equal(unchecked((int)0x80030001), lockRegion(comPtr, 0, 1, 0));
        Assert.Equal(unchecked((int)0x80030001), unlockRegion(comPtr, 0, 1, 0));

        ulong newPos = 999;
        Assert.Equal(0, seek(comPtr, 6, 0, &newPos));
        Assert.Equal(6UL, newPos);
        Assert.Equal(6, stream.Position);

        // Clone preserves cursor independently and releases cleanly
        nint clonedPtr = 0;
        Assert.Equal(0, clone(comPtr, &clonedPtr));
        Assert.NotEqual(0, clonedPtr);
        var clonedBuf = new byte[5];
        fixed (byte* cPtr = clonedBuf)
        {
            Assert.Equal(0, read(clonedPtr, cPtr, 5, &bytesRead));
            Assert.Equal("Cails", Encoding.UTF8.GetString(clonedBuf));
        }

        Assert.Equal(6, stream.Position); // Original cursor untouched by clone read
        Assert.Equal(0u, release(clonedPtr));

        // CopyTo transfers bytes to destination COM IStream::Write slot [4]
        var sinkList = new List<byte>();
        var sinkHandle = GCHandle.Alloc(sinkList);
        var sinkVtbl = (nint*)NativeMemory.AllocZeroed(5, (nuint)sizeof(nint));
        var sinkObj = (nint*)NativeMemory.AllocZeroed(2, (nuint)sizeof(nint));
        try
        {
            sinkVtbl[4] = (nint)(delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)&SinkStreamWrite;
            sinkObj[0] = (nint)sinkVtbl;
            sinkObj[1] = GCHandle.ToIntPtr(sinkHandle);
            ulong cbRead = 0, cbWritten = 0;
            Assert.Equal(0, copyTo(comPtr, (nint)sinkObj, 5, &cbRead, &cbWritten));
            Assert.Equal(5UL, cbRead);
            Assert.Equal(5UL, cbWritten);
            Assert.Equal("Cails", Encoding.UTF8.GetString(sinkList.ToArray()));
        }
        finally
        {
            NativeMemory.Free(sinkVtbl);
            NativeMemory.Free(sinkObj);
            sinkHandle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe int SinkStreamWrite(nint thisPtr, byte* pv, uint cb, uint* pcbWritten)
    {
        var list = (List<byte>)GCHandle.FromIntPtr(((nint*)thisPtr)[1]).Target!;
        for (var i = 0; i < cb; i++) { list.Add(pv[i]); }
        if (pcbWritten is not null) { *pcbWritten = cb; }
        return 0;
    }

    [Fact]
    public async Task WebView2ComBridgeDrivesAllCoreWebView2VtableSlotsEndToEnd()
    {
        var dispatcher = new WindowsUiDispatcher();
        dispatcher.BindCurrentThread(0);

        using var fakeEnv = new FakeWebView2ComEnvironment();
        using var webView = new WindowsWebViewHandle(dispatcher, "main", enableDevTools: true);

        // Queue start script, initial navigation, and outbound message before controller attaches
        webView.AddDocumentStartScript("window.__boot = true;");
        webView.Navigate(new Uri("cails://app/index.html"));
        await webView.PostMessageJsonAsync("gp1:queued");

        Uri? receivedOrigin = null;
        string? receivedMessage = null;
        webView.MessageReceived += (_, e) => { receivedOrigin = e.SourceOrigin; receivedMessage = e.MessageJson; };

        webView.NavigationStarting += (_, e) =>
        {
            if (e.TargetUri.Host == "evil.example") { e.Cancel = true; }
        };

        webView.AssetRequestReceived += (_, e) =>
        {
            e.Response = new WebViewAssetResponse(
                200,
                "text/plain; charset=utf-8",
                Encoding.UTF8.GetBytes("HELLO_COM_ASSET"),
                new Dictionary<string, string> { ["X-Cails"] = "ok" });
        };

        await webView.AttachEnvironmentComPointerAsync(
            fakeEnv.EnvironmentPtr, hwnd: 1234, new Win32Rect { Right = 800, Bottom = 600 }, freeComStrings: false);

        Assert.True(fakeEnv.ScriptEnabled);
        Assert.True(fakeEnv.WebMessageEnabled);
        Assert.True(fakeEnv.DevToolsEnabled);
        Assert.Equal("https://cails.localhost/*", fakeEnv.ResourceFilter);
        Assert.Contains("window.__boot = true;", fakeEnv.StartScripts);
        Assert.Contains("https://cails.localhost/index.html", fakeEnv.NavigatedUris);
        Assert.Contains("gp1:queued", fakeEnv.PostedMessages);

        // Live calls after attach
        await webView.PostMessageJsonAsync("gp1:live");
        Assert.Contains("gp1:live", fakeEnv.PostedMessages);
        var evalResult = await webView.EvaluateJavaScriptAsync("1 + 1");
        Assert.Equal("\"evaluated-ok\"", evalResult);
        webView.OpenDevTools();
        Assert.True(fakeEnv.DevToolsOpened);
        webView.Reload();
        Assert.True(fakeEnv.ReloadCalled);

        // Native events -> C# callbacks
        fakeEnv.FireNavigationStarting("https://evil.example/phish");
        Assert.True(fakeEnv.NavigationCancelled);

        fakeEnv.FireWebMessageReceived("https://cails.localhost/index.html", "gp1:inbound");
        Assert.Equal(new Uri("https://cails.localhost/index.html"), receivedOrigin);
        Assert.Equal("gp1:inbound", receivedMessage);

        // Fail-closed origin when Source is empty/invalid
        fakeEnv.FireWebMessageReceived(string.Empty, "gp1:bad-source");
        Assert.Equal(new Uri("about:blank"), receivedOrigin);

        // Native WebResourceRequested -> deferral -> ComMemoryStreamAdapter -> CreateWebResourceResponse
        fakeEnv.FireWebResourceRequested("GET", "https://cails.localhost/hello.txt");
        for (var i = 0; i < 40 && !fakeEnv.DeferralCompleted; i++) { await Task.Delay(10); }

        Assert.True(fakeEnv.DeferralCompleted);
        Assert.True(fakeEnv.PutResponseCalled);
        Assert.Equal(200, fakeEnv.LastResponseStatus);
        Assert.Contains("Content-Type: text/plain; charset=utf-8", fakeEnv.LastResponseHeaders, StringComparison.Ordinal);
        Assert.Contains("X-Cails: ok", fakeEnv.LastResponseHeaders, StringComparison.Ordinal);
        Assert.Equal("HELLO_COM_ASSET", Encoding.UTF8.GetString(fakeEnv.LastResponseBody));

        webView.Dispose();
        Assert.True(fakeEnv.ControllerClosed);
    }

    [Fact]
    public void WindowsMenuServiceKeepsPopupCommandsIsolatedFromApplicationMenu()
    {
        var appClicked = 0;
        var popupClicked = 0;
        var menuService = new WindowsMenuService();
        menuService.SetApplicationMenu(new MenuDefinition(
        [
            new MenuItemDefinition("file.save", "Save", Accelerator: "Ctrl+S", OnClick: () => appClicked++),
        ]));

        menuService.PopupCommandTable.Rebuild(new MenuDefinition(
        [
            new MenuItemDefinition("ctx.copy", "Copy", OnClick: () => popupClicked++),
        ]));

        Assert.True(menuService.TryInvokeItem("file.save"));
        Assert.True(menuService.TryInvokeItem("ctx.copy"));
        Assert.Equal(1, appClicked);
        Assert.Equal(1, popupClicked);
    }

    [Fact]
    public void WebView2StaticInteropDetectsMissingRuntimeHResultAndExposesSecureOrigin()
    {
        Assert.Equal("https://cails.localhost/", WebView2StaticInterop.VirtualHostOrigin);
        Assert.True(WebView2StaticInterop.IsRuntimeMissingHResult(WebView2StaticInterop.HResultRuntimeNotFound));
        Assert.False(WebView2StaticInterop.IsRuntimeMissingHResult(0));
        Assert.Contains("WebView2 Runtime", WebView2StaticInterop.GetMissingRuntimeGuidance(), StringComparison.Ordinal);

        var host = new WindowsPlatformHost();
        Assert.Equal("Windows.WebView2", host.PlatformName);
    }
}
