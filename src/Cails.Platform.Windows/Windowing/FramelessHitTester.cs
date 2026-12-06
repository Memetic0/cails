using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Windows.Interop.Types;

namespace Cails.Platform.Windows.Windowing;

/// <summary>
/// Pure Win32 frameless window geometry calculator for <c>WM_NCHITTEST</c> resize borders and
/// <c>WM_NCCALCSIZE</c> maximized work-area clamping (preserving Aero Snap without taskbar overlap).
/// </summary>
public static class FramelessHitTester
{
    public const int HtClient = 1;
    public const int HtLeft = 10;
    public const int HtRight = 11;
    public const int HtTop = 12;
    public const int HtTopLeft = 13;
    public const int HtTopRight = 14;
    public const int HtBottom = 15;
    public const int HtBottomLeft = 16;
    public const int HtBottomRight = 17;

    /// <summary>
    /// Computes the Win32 hit-test result for a cursor coordinate inside a frameless window.
    /// </summary>
    public static int HitTest(Win32Rect windowRect, Win32Point cursorScreen, int resizeBorderLogicalPx, uint dpi, bool resizable)
    {
        if (!resizable)
        {
            return HtClient;
        }

        var border = Math.Max(4, DpiScaleCalculator.LogicalToPhysical(resizeBorderLogicalPx, dpi));
        var onLeft = cursorScreen.X >= windowRect.Left && cursorScreen.X < windowRect.Left + border;
        var onRight = cursorScreen.X <= windowRect.Right && cursorScreen.X >= windowRect.Right - border;
        var onTop = cursorScreen.Y >= windowRect.Top && cursorScreen.Y < windowRect.Top + border;
        var onBottom = cursorScreen.Y <= windowRect.Bottom && cursorScreen.Y >= windowRect.Bottom - border;

        if (onTop && onLeft) return HtTopLeft;
        if (onTop && onRight) return HtTopRight;
        if (onBottom && onLeft) return HtBottomLeft;
        if (onBottom && onRight) return HtBottomRight;
        if (onLeft) return HtLeft;
        if (onRight) return HtRight;
        if (onTop) return HtTop;
        if (onBottom) return HtBottom;
        return HtClient;
    }

    /// <summary>
    /// Clamps a maximized frameless window rect to the monitor work area so it never overlaps the Windows taskbar.
    /// </summary>
    public static Win32Rect ClampMaximizedClientRect(Win32Rect proposedRect, WindowBounds monitorWorkArea)
    {
        return new Win32Rect
        {
            Left = Math.Max(proposedRect.Left, monitorWorkArea.X),
            Top = Math.Max(proposedRect.Top, monitorWorkArea.Y),
            Right = Math.Min(proposedRect.Right, monitorWorkArea.X + monitorWorkArea.Width),
            Bottom = Math.Min(proposedRect.Bottom, monitorWorkArea.Y + monitorWorkArea.Height),
        };
    }
}
