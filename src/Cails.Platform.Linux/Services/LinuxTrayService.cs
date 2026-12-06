using System.Collections.Concurrent;
using System.Globalization;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Linux.Interop;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux GIO D-Bus <c>org.kde.StatusNotifierItem</c> system tray service with graceful fallback when no watcher is present.
/// </summary>
public sealed class LinuxTrayService : ITrayService
{
    private readonly ConcurrentDictionary<LinuxTrayHandle, byte> _active = new();
    private int _nextId;

    /// <summary>Initializes a new <see cref="LinuxTrayService"/>.</summary>
    public LinuxTrayService()
    {
        LinuxLibraryResolver.EnsureRegistered();
    }

    /// <inheritdoc />
    public bool HasActiveIcon => !_active.IsEmpty;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var id = string.Create(CultureInfo.InvariantCulture, $"cails-tray-{Interlocked.Increment(ref _nextId)}");
        var handle = new LinuxTrayHandle(id, options, h => _active.TryRemove(h, out _));
        _active[handle] = 0;
        return handle;
    }
}
