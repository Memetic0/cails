using System.Text;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Windows.Hosting;
using Cails.Platform.Windows.Interop.Types;
using Cails.Platform.Windows.WebView;
using Cails.Platform.Windows.Windowing;
using Xunit;

namespace Cails.Conformance.Tests.Windows;

public sealed unsafe class WindowsBackendTests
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
    public void ComMemoryStreamAdapterExposesWorkingUnmanagedIStreamVtable()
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

        var iidStream = new Guid("0000000C-0000-0000-C000-000000000046");
        nint queried = 0;
        Assert.Equal(0, queryInterface(comPtr, &iidStream, &queried));
        Assert.Equal(comPtr, queried);
        Assert.Equal(2, stream.ReferenceCount);
        Assert.Equal(3u, addRef(comPtr));
        Assert.Equal(2u, release(comPtr));
        Assert.Equal(1u, release(comPtr));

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

        ulong newPos = 999;
        Assert.Equal(0, seek(comPtr, 6, 0, &newPos));
        Assert.Equal(6UL, newPos);
        Assert.Equal(6, stream.Position);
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
