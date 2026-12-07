using System.Collections.Concurrent;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS <c>NSStatusBar</c> system menu bar tray service.
/// </summary>
public sealed class MacOSTrayService : ITrayService
{
    private readonly MacOSUiDispatcher? _dispatcher;
    private readonly ConcurrentDictionary<MacOSTrayHandle, byte> _active = new();

    /// <summary>Initializes a new instance of the <see cref="MacOSTrayService"/> class.</summary>
    public MacOSTrayService()
    {
        MacOSLibraryResolver.EnsureRegistered();
    }

    internal MacOSTrayService(MacOSUiDispatcher dispatcher)
        : this()
    {
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public bool HasActiveIcon => !_active.IsEmpty;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (_dispatcher is { IsRunning: true } && !_dispatcher.CheckAccess())
        {
            return _dispatcher.InvokeAsync(() => CreateCore(options)).AsTask().GetAwaiter().GetResult();
        }

        return CreateCore(options);
    }

    private MacOSTrayHandle CreateCore(TrayOptions options)
    {
        var handle = new MacOSTrayHandle(options, h => _active.TryRemove(h, out _), _dispatcher);
        _active[handle] = 0;
        return handle;
    }
}
