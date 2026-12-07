using System.Collections.Concurrent;
using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;
using Cails.Platform.MacOS.Services;
using Cails.Platform.MacOS.Windowing;

namespace Cails.Platform.MacOS.Hosting;

/// <summary>
/// macOS AppKit + <c>WKWebView</c> implementation of <see cref="IPlatformHost"/>.
/// </summary>
public sealed class MacOSPlatformHost : IPlatformHost
{
    private readonly MacOSUiDispatcher _dispatcher = new();
    private readonly ConcurrentDictionary<string, MacOSWindowHandle> _windows = new(StringComparer.Ordinal);
    private int _exitCode;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="MacOSPlatformHost"/> class.</summary>
    public MacOSPlatformHost()
    {
        MacOSLibraryResolver.EnsureRegistered();
        Menus = new MacOSMenuService(_dispatcher);
        Dialogs = new MacOSDialogService(_dispatcher);
        Tray = new MacOSTrayService(_dispatcher);
        Clipboard = new MacOSClipboardService(_dispatcher);
        Screens = new MacOSScreenService(_dispatcher);
    }

    /// <inheritdoc />
    public string PlatformName => "macOS.WKWebView";
    /// <inheritdoc />
    public IUiDispatcher Dispatcher => _dispatcher;
    /// <inheritdoc />
    public IMenuService Menus { get; }
    /// <inheritdoc />
    public IDialogService Dialogs { get; }
    /// <inheritdoc />
    public ITrayService Tray { get; }
    /// <inheritdoc />
    public IClipboardService Clipboard { get; }
    /// <inheritdoc />
    public IScreenService Screens { get; }
    /// <inheritdoc />
    public WindowTheme SystemTheme => OperatingSystem.IsMacOS() && MacOSAppInterop.IsDarkTheme() != 0 ? WindowTheme.Dark : WindowTheme.Light;

    /// <inheritdoc />
    public event EventHandler? Ready;
    /// <inheritdoc />
    public event EventHandler<SecondInstanceEventArgs>? SecondInstanceLaunched;
    /// <inheritdoc />
    public event EventHandler<BeforeQuitEventArgs>? BeforeQuit;
    /// <inheritdoc />
    public event EventHandler<ThemeChangedEventArgs>? ThemeChanged;

    internal void NotifyThemeChanged(WindowTheme theme) => ThemeChanged?.Invoke(this, new ThemeChangedEventArgs(theme));
    internal void NotifySecondInstance(SecondInstanceEventArgs args) => SecondInstanceLaunched?.Invoke(this, args);

    /// <inheritdoc />
    public IWindowHandle CreateWindow(string windowId, WindowOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _dispatcher.VerifyAccess();

        var win = new MacOSWindowHandle(_dispatcher, windowId, options);
        _windows[windowId] = win;
        win.Closed += (_, _) => _windows.TryRemove(windowId, out _);
        return win;
    }

    /// <inheritdoc />
    public Task<int> RunAsync(CancellationToken ct = default)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return Task.FromException<int>(new PlatformNotSupportedException("MacOSPlatformHost requires macOS."));
        }

        _dispatcher.BindCurrentThread();
        if (MacOSAppInterop.Init() == 0)
        {
            _dispatcher.MarkStopped();
            return Task.FromException<int>(new InvalidOperationException("Failed to initialize AppKit NSApplication."));
        }
        using var ctReg = ct.Register(() => RequestShutdown(0));
        _dispatcher.Post(() => Ready?.Invoke(this, EventArgs.Empty));
        try { MacOSAppInterop.Run(); }
        finally { _dispatcher.MarkStopped(); }
        return Task.FromResult(Volatile.Read(ref _exitCode));
    }

    /// <inheritdoc />
    public void RequestShutdown(int exitCode = 0)
    {
        Volatile.Write(ref _exitCode, exitCode);
        _dispatcher.Post(() =>
        {
            var args = new BeforeQuitEventArgs();
            BeforeQuit?.Invoke(this, args);
            if (!args.Cancel && OperatingSystem.IsMacOS()) { MacOSAppInterop.Stop(); }
        });
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) { RequestShutdown(0); }
        return ValueTask.CompletedTask;
    }
}
