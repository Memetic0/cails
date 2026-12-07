using System.Collections.Concurrent;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Windows.Interop;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows <c>Shell_NotifyIconW</c> system tray service.
/// </summary>
public sealed class WindowsTrayService : ITrayService
{
    private readonly ConcurrentDictionary<uint, WindowsTrayHandle> _activeById = new();
    private readonly WindowsMenuService? _menuService;
    private nint _sinkHwnd;
    private uint _nextId;

    /// <summary>Initializes a new instance of the <see cref="WindowsTrayService"/> class.</summary>
    public WindowsTrayService()
        : this(null)
    {
    }

    internal WindowsTrayService(WindowsMenuService? menuService)
    {
        _menuService = menuService;
    }

    /// <inheritdoc />
    public bool HasActiveIcon => !_activeById.IsEmpty;

    internal void BindMessageSink(nint sinkHwnd) => _sinkHwnd = sinkHwnd;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var id = Interlocked.Increment(ref _nextId);
        var handle = new WindowsTrayHandle(id, _sinkHwnd, options, h => _activeById.TryRemove(h.IconId, out _));
        _activeById[id] = handle;
        return handle;
    }

    internal void HandleTrayCallback(uint iconId, uint mouseMessage, nint sinkHwnd)
    {
        if (!_activeById.TryGetValue(iconId, out var handle)) { return; }
        if (mouseMessage == User32Interop.WmLButtonUp)
        {
            handle.RaiseClicked();
        }
        else if (mouseMessage == User32Interop.WmRButtonUp && handle.CurrentMenu is { } menu)
        {
            _menuService?.ShowPopupAt(sinkHwnd, menu);
        }
    }
}
