using System.Collections.Concurrent;
using System.Text.Json;
using Cails.Core.Desktop.Serialization;
using Cails.Core.Desktop.Types;
using Cails.Core.Events;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Desktop;

/// <summary>
/// Bridges native OS window file-drop and system theme-change events into the <see cref="IEventBus"/>
/// (<c>cails:file-drop</c> and <c>cails:theme-changed</c>).
/// </summary>
public sealed class DesktopEventForwarder : IDisposable
{
    private readonly IPlatformHost _platform;
    private readonly IWindowManager _windowManager;
    private readonly IEventBus _eventBus;
    private readonly ConcurrentDictionary<string, EventHandler<FilesDroppedEventArgs>> _dropHandlers = new(StringComparer.Ordinal);
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="DesktopEventForwarder"/> class.</summary>
    public DesktopEventForwarder(IPlatformHost platform, IWindowManager windowManager, IEventBus eventBus)
    {
        _platform = platform ?? throw new ArgumentNullException(nameof(platform));
        _windowManager = windowManager ?? throw new ArgumentNullException(nameof(windowManager));
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

        _platform.ThemeChanged += OnThemeChanged;
        _windowManager.WindowCreated += OnWindowCreated;
        _windowManager.WindowClosed += OnWindowClosed;

        foreach (var existing in _windowManager.All)
        {
            AttachWindow(existing);
        }
    }

    internal void AttachWindow(IWindowHandle window)
    {
        EventHandler<FilesDroppedEventArgs> handler = (_, args) =>
        {
            var payload = new FileDropWirePayload(args.Paths, args.X, args.Y);
            var jsonEl = JsonSerializer.SerializeToElement(payload, CailsDesktopJsonContext.Default.FileDropWirePayload);
            _ = Task.Run(() => _eventBus.EmitToWindowAsync(window.Id, "cails:file-drop", jsonEl, CancellationToken.None));
        };

        if (_dropHandlers.TryAdd(window.Id, handler))
        {
            window.FilesDropped += handler;
        }
    }

    private void OnWindowCreated(object? sender, IWindowHandle window) => AttachWindow(window);

    private void OnWindowClosed(object? sender, IWindowHandle window)
    {
        if (_dropHandlers.TryRemove(window.Id, out var handler))
        {
            window.FilesDropped -= handler;
        }
    }

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        var name = e.Theme == WindowTheme.Dark ? "dark" : "light";
        var payload = new ThemeWirePayload(name);
        var jsonEl = JsonSerializer.SerializeToElement(payload, CailsDesktopJsonContext.Default.ThemeWirePayload);
        _ = Task.Run(() => _eventBus.EmitAsync("cails:theme-changed", jsonEl, CancellationToken.None));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _platform.ThemeChanged -= OnThemeChanged;
        _windowManager.WindowCreated -= OnWindowCreated;
        _windowManager.WindowClosed -= OnWindowClosed;
        foreach (var window in _windowManager.All)
        {
            OnWindowClosed(this, window);
        }
    }
}
