using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.Mock.Dispatching;

namespace Cails.Platform.Mock.Clipboard;

/// <summary>
/// Headless in-memory implementation of <see cref="IClipboardService"/>.
/// </summary>
public sealed class MockClipboardService : IClipboardService
{
    private readonly MockUiDispatcher _dispatcher;
    private string? _text;

    internal MockClipboardService(MockUiDispatcher dispatcher) => _dispatcher = dispatcher;

    /// <inheritdoc />
    public ValueTask<string?> GetTextAsync(CancellationToken ct = default)
        => _dispatcher.InvokeAsync(() => _text, ct);

    /// <inheritdoc />
    public ValueTask SetTextAsync(string text, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _dispatcher.InvokeAsync(() => { _text = text; }, ct);
    }

    /// <inheritdoc />
    public ValueTask ClearAsync(CancellationToken ct = default)
        => _dispatcher.InvokeAsync(() => { _text = null; }, ct);
}
