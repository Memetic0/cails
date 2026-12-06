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
using Cails.Platform.Windows.Dispatching;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Services;
using Cails.Platform.Windows.Windowing;

namespace Cails.Platform.Windows.Hosting;

/// <summary>
/// Windows Win32 + WebView2 implementation of <see cref="IPlatformHost"/>.
/// </summary>
public sealed class WindowsPlatformHost : IPlatformHost
{
    private readonly WindowsUiDispatcher _dispatcher = new();
    private readonly ConcurrentDictionary<string, WindowsWindowHandle> _windows = new(StringComparer.Ordinal);
    private int _exitCode;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="WindowsPlatformHost"/> class.</summary>
    public WindowsPlatformHost()
    {
        Menus = new WindowsMenuService();
        Dialogs = new WindowsDialogService();
        Tray = new WindowsTrayService();
        Clipboard = new WindowsClipboardService();
        Screens = new WindowsScreenService();
    }

    /// <inheritdoc />
    public string PlatformName => "Windows.WebView2";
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
    public WindowTheme SystemTheme => WindowTheme.Light;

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

        nint hwnd = 0;
        if (OperatingSystem.IsWindows())
        {
            const uint overlappedWindow = 0x00CF0000;
            const uint popupWindow = 0x80000000 | 0x00040000;
            hwnd = User32Interop.CreateWindowExW(
                0, "STATIC", options.Title, options.Frameless ? popupWindow : overlappedWindow,
                options.X ?? 100, options.Y ?? 100, options.Width, options.Height, 0, 0, 0, 0);
        }

        var win = new WindowsWindowHandle(_dispatcher, windowId, options, hwnd);
        _windows[windowId] = win;
        win.Closed += (_, _) => _windows.TryRemove(windowId, out _);
        return win;
    }

    /// <inheritdoc />
    public Task<int> RunAsync(CancellationToken ct = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return Task.FromException<int>(new PlatformNotSupportedException("WindowsPlatformHost requires Windows."));
        }

        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var uiThread = new Thread(() => RunStaLoop(tcs, ct)) { Name = "Cails.Windows.StaUiThread", IsBackground = false };
        uiThread.SetApartmentState(ApartmentState.STA);
        uiThread.Start();
        return tcs.Task;
    }

    /// <inheritdoc />
    public void RequestShutdown(int exitCode = 0)
    {
        Volatile.Write(ref _exitCode, exitCode);
        _dispatcher.Post(() =>
        {
            var args = new BeforeQuitEventArgs();
            BeforeQuit?.Invoke(this, args);
            if (!args.Cancel && OperatingSystem.IsWindows()) { User32Interop.PostQuitMessage(exitCode); }
        });
    }

    private void RunStaLoop(TaskCompletionSource<int> tcs, CancellationToken ct)
    {
        try
        {
            User32Interop.SetProcessDpiAwarenessContext(User32Interop.DpiAwarenessPerMonitorAwareV2);
            var msgHwnd = User32Interop.CreateWindowExW(0, "STATIC", "CailsMessageSink", 0, 0, 0, 0, 0, 0, 0, 0, 0);
            _dispatcher.BindCurrentThread(msgHwnd);

            using var ctReg = ct.Register(() => RequestShutdown(0));
            _dispatcher.Post(() => Ready?.Invoke(this, EventArgs.Empty));

            while (User32Interop.GetMessageW(out var msg, 0, 0, 0) > 0)
            {
                if (msg.Message == User32Interop.WmCailsDispatch)
                {
                    _dispatcher.DrainPending();
                    continue;
                }

                User32Interop.TranslateMessage(in msg);
                User32Interop.DispatchMessageW(in msg);
            }

            if (msgHwnd != 0) { User32Interop.DestroyWindow(msgHwnd); }
            tcs.TrySetResult(Volatile.Read(ref _exitCode));
        }
        catch (Exception ex) { tcs.TrySetException(ex); }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) { RequestShutdown(0); }
        return ValueTask.CompletedTask;
    }
}
