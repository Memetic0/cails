using System.Collections.Concurrent;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS <c>NSStatusBar</c> system menu bar tray service.
/// </summary>
public sealed class MacOSTrayService : ITrayService
{
    private readonly ConcurrentDictionary<MacOSTrayHandle, byte> _active = new();

    /// <inheritdoc />
    public bool HasActiveIcon => !_active.IsEmpty;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var handle = new MacOSTrayHandle(options, h => _active.TryRemove(h, out _));
        _active[handle] = 0;
        return handle;
    }
}
