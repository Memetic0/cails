using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Platform.Windows.Windowing;

/// <summary>
/// Computes Win32 PerMonitorV2 DPI scaling factors and scaled bounds for <c>WM_DPICHANGED</c> handling.
/// </summary>
public static class DpiScaleCalculator
{
    /// <summary>Standard Windows 96-DPI baseline.</summary>
    public const double BaselineDpi = 96.0;

    /// <summary>Converts a Win32 DPI value (e.g., 96, 144, 192) into a logical scale factor.</summary>
    public static double ToScaleFactor(uint dpi) => dpi == 0 ? 1.0 : dpi / BaselineDpi;

    /// <summary>Converts logical device-independent pixels into physical pixels for a given DPI.</summary>
    public static int LogicalToPhysical(int logicalPixels, uint dpi)
        => (int)Math.Round(logicalPixels * ToScaleFactor(dpi), MidpointRounding.AwayFromZero);

    /// <summary>Scales window bounds when moving between monitors with different DPI values.</summary>
    public static WindowBounds ScaleBounds(WindowBounds bounds, uint fromDpi, uint toDpi)
    {
        bounds.Validate();
        var ratio = ToScaleFactor(toDpi) / ToScaleFactor(fromDpi);
        var width = Math.Max(1, (int)Math.Round(bounds.Width * ratio, MidpointRounding.AwayFromZero));
        var height = Math.Max(1, (int)Math.Round(bounds.Height * ratio, MidpointRounding.AwayFromZero));
        return new WindowBounds(bounds.X, bounds.Y, width, height);
    }
}
