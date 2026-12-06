using System.Collections.Concurrent;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows <c>Shell_NotifyIconW</c> system tray service.
/// </summary>
public sealed class WindowsTrayService : ITrayService
{
    private readonly ConcurrentDictionary<WindowsTrayHandle, byte> _active = new();
    private uint _nextId;

    /// <inheritdoc />
    public bool HasActiveIcon => !_active.IsEmpty;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var id = Interlocked.Increment(ref _nextId);
        var handle = new WindowsTrayHandle(id, options, h => _active.TryRemove(h, out _));
        _active[handle] = 0;
        return handle;
    }
}
