using Cails.Platform.Abstractions.Clipboard;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS clipboard service scaffold (full NSPasteboard integration completed in Phase 5).
/// </summary>
public sealed class MacOSClipboardService : IClipboardService
{
    private string? _buffer;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken ct = default) => ValueTask.FromResult(_buffer);

    /// <inheritdoc />
    public ValueTask SetTextAsync(string text, CancellationToken ct = default) { _buffer = text; return ValueTask.CompletedTask; }

    /// <inheritdoc />
    public ValueTask ClearAsync(CancellationToken ct = default) { _buffer = null; return ValueTask.CompletedTask; }
}
