using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.Windows.Interop;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows Win32 <c>CF_UNICODETEXT</c> clipboard service with UTF-16 round-trip support.
/// </summary>
public sealed class WindowsClipboardService : IClipboardService
{
    private string? _fallbackText;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows())
        {
            return ValueTask.FromResult(_fallbackText);
        }

        return ValueTask.FromResult(ReadWin32Text());
    }

    /// <inheritdoc />
    public ValueTask SetTextAsync(string text, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        ct.ThrowIfCancellationRequested();
        _fallbackText = text;
        if (OperatingSystem.IsWindows())
        {
            WriteWin32Text(text);
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask ClearAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _fallbackText = null;
        if (OperatingSystem.IsWindows() && Win32ClipboardInterop.OpenClipboard(0))
        {
            try { Win32ClipboardInterop.EmptyClipboard(); }
            finally { Win32ClipboardInterop.CloseClipboard(); }
        }

        return ValueTask.CompletedTask;
    }

    private static string? ReadWin32Text()
    {
        if (!Win32ClipboardInterop.OpenClipboard(0)) { return null; }
        try
        {
            var handle = Win32ClipboardInterop.GetClipboardData(Win32ClipboardInterop.CfUnicodeText);
            if (handle == 0) { return null; }
            var ptr = Win32ClipboardInterop.GlobalLock(handle);
            if (ptr == 0) { return null; }
            try { return Marshal.PtrToStringUni(ptr); }
            finally { Win32ClipboardInterop.GlobalUnlock(handle); }
        }
        finally
        {
            Win32ClipboardInterop.CloseClipboard();
        }
    }

    private static unsafe void WriteWin32Text(string text)
    {
        if (!Win32ClipboardInterop.OpenClipboard(0)) { return; }
        try
        {
            Win32ClipboardInterop.EmptyClipboard();
            var byteCount = (nuint)((text.Length + 1) * sizeof(char));
            var hGlobal = Win32ClipboardInterop.GlobalAlloc(Win32ClipboardInterop.GmemMoveable, byteCount);
            if (hGlobal == 0) { return; }

            var ptr = Win32ClipboardInterop.GlobalLock(hGlobal);
            if (ptr == 0) { Win32ClipboardInterop.GlobalFree(hGlobal); return; }

            try
            {
                var dest = new Span<char>((void*)ptr, text.Length + 1);
                text.AsSpan().CopyTo(dest);
                dest[text.Length] = '\0';
            }
            finally
            {
                Win32ClipboardInterop.GlobalUnlock(hGlobal);
            }

            if (Win32ClipboardInterop.SetClipboardData(Win32ClipboardInterop.CfUnicodeText, hGlobal) == 0)
            {
                Win32ClipboardInterop.GlobalFree(hGlobal);
            }
        }
        finally
        {
            Win32ClipboardInterop.CloseClipboard();
        }
    }
}
