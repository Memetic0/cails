using System.Text;
using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux GTK 3 <c>GtkClipboard</c> UTF-8 clipboard service.
/// </summary>
public sealed class LinuxClipboardService : IClipboardService
{
    private readonly LinuxUiDispatcher? _dispatcher;
    private string? _fallbackText;

    /// <summary>Initializes a new standalone <see cref="LinuxClipboardService"/>.</summary>
    public LinuxClipboardService() { }

    internal LinuxClipboardService(LinuxUiDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public async ValueTask<string?> GetTextAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (_dispatcher is null || !_dispatcher.IsRunning)
        {
            return _fallbackText;
        }

        return await _dispatcher.InvokeAsync(ReadNativeText, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask SetTextAsync(string text, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        ct.ThrowIfCancellationRequested();
        _fallbackText = text;
        if (_dispatcher is null || !_dispatcher.IsRunning)
        {
            return;
        }

        await _dispatcher.InvokeAsync(() => LinuxDesktopInterop.ClipboardSetText(text), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ClearAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _fallbackText = null;
        if (_dispatcher is null || !_dispatcher.IsRunning)
        {
            return;
        }

        await _dispatcher.InvokeAsync(LinuxDesktopInterop.ClipboardClear, ct).ConfigureAwait(false);
    }

    private static unsafe string? ReadNativeText()
    {
        var required = LinuxDesktopInterop.ClipboardGetText(null, 0);
        if (required < 0)
        {
            return null;
        }

        if (required == 0)
        {
            return string.Empty;
        }

        var buffer = new byte[required + 1];
        fixed (byte* ptr = buffer)
        {
            var written = LinuxDesktopInterop.ClipboardGetText(ptr, buffer.Length);
            return written < 0 ? null : Encoding.UTF8.GetString(buffer, 0, Math.Min(written, required));
        }
    }
}
