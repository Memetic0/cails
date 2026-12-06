using Cails.Platform.Abstractions.Clipboard;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux clipboard service (full GTK clipboard integration completed in Phase 5).
/// </summary>
public sealed class LinuxClipboardService : IClipboardService
{
    private string? _fallbackBuffer;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken ct = default) => ValueTask.FromResult(_fallbackBuffer);

    /// <inheritdoc />
    public ValueTask SetTextAsync(string text, CancellationToken ct = default) { _fallbackBuffer = text; return ValueTask.CompletedTask; }

    /// <inheritdoc />
    public ValueTask ClearAsync(CancellationToken ct = default) { _fallbackBuffer = null; return ValueTask.CompletedTask; }
}
