using System.Buffers.Binary;

namespace Cails.Platform.Windows.Tray;

/// <summary>
/// Validates PNG icon payloads and computes DPI-aware Win32 <c>HICON</c> resource metrics.
/// </summary>
public static class WindowsPngIconBuilder
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Checks whether the provided byte span starts with a valid PNG signature and IHDR header.</summary>
    public static bool IsValidPng(ReadOnlySpan<byte> data)
        => data.Length >= 24 && data[..8].SequenceEqual(PngSignature);

    /// <summary>Extracts width and height from a PNG IHDR chunk, returning <see langword="false"/> if invalid.</summary>
    public static bool TryReadPngDimensions(ReadOnlySpan<byte> data, out int width, out int height)
    {
        if (!IsValidPng(data))
        {
            width = 0;
            height = 0;
            return false;
        }

        width = BinaryPrimitives.ReadInt32BigEndian(data.Slice(16, 4));
        height = BinaryPrimitives.ReadInt32BigEndian(data.Slice(20, 4));
        return width > 0 && height > 0;
    }

    /// <summary>Computes the target Win32 small tray icon pixel dimension for the given DPI (base 16px at 96 DPI).</summary>
    public static int GetScaledTrayIconPixels(uint dpi)
    {
        var effectiveDpi = dpi == 0 ? 96u : dpi;
        return Math.Max(16, (int)Math.Round(16.0 * effectiveDpi / 96.0));
    }

    /// <summary>
    /// Wraps raw PNG bytes in a single-entry ICO container buffer compatible with Win32 icon resources.
    /// </summary>
    public static byte[] WrapPngAsIco(ReadOnlySpan<byte> pngBytes)
    {
        if (!TryReadPngDimensions(pngBytes, out var w, out var h))
        {
            throw new ArgumentException("Input is not a valid PNG image.", nameof(pngBytes));
        }

        const int headerSize = 6 + 16;
        var ico = new byte[headerSize + pngBytes.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(0, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(2, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(4, 2), 1);
        ico[6] = w >= 256 ? (byte)0 : (byte)w;
        ico[7] = h >= 256 ? (byte)0 : (byte)h;
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(10, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(12, 2), 32);
        BinaryPrimitives.WriteInt32LittleEndian(ico.AsSpan(14, 4), pngBytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(ico.AsSpan(18, 4), headerSize);
        pngBytes.CopyTo(ico.AsSpan(headerSize));
        return ico;
    }
}
