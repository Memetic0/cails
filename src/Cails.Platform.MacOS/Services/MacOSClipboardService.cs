using System.Text;
using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS AppKit <c>NSPasteboard</c> UTF-8 clipboard service.
/// </summary>
public sealed class MacOSClipboardService : IClipboardService
{
    private string? _fallbackText;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsMacOS())
        {
            return ValueTask.FromResult(_fallbackText);
        }

        return ValueTask.FromResult(ReadNativeText());
    }

    /// <inheritdoc />
    public ValueTask SetTextAsync(string text, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        ct.ThrowIfCancellationRequested();
        _fallbackText = text;
        if (OperatingSystem.IsMacOS())
        {
            MacOSDesktopInterop.ClipboardSetText(text);
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask ClearAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _fallbackText = null;
        if (OperatingSystem.IsMacOS())
        {
            MacOSDesktopInterop.ClipboardClear();
        }

        return ValueTask.CompletedTask;
    }

    private static unsafe string? ReadNativeText()
    {
        var required = MacOSDesktopInterop.ClipboardGetText(null, 0);
        if (required < 0) { return null; }
        if (required == 0) { return string.Empty; }

        var buffer = new byte[required + 1];
        fixed (byte* ptr = buffer)
        {
            var written = MacOSDesktopInterop.ClipboardGetText(ptr, buffer.Length);
            return written < 0 ? null : Encoding.UTF8.GetString(buffer, 0, Math.Min(written, required));
        }
    }
}
