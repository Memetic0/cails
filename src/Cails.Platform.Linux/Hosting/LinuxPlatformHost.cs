using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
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
using Cails.Platform.Linux.Diagnostics;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;
using Cails.Platform.Linux.Services;
using Cails.Platform.Linux.WebView;
using Cails.Platform.Linux.Windowing;

namespace Cails.Platform.Linux.Hosting;

/// <summary>
/// Linux GTK 3 + WebKit2GTK 4.1 implementation of <see cref="IPlatformHost"/>.
/// </summary>
public sealed unsafe class LinuxPlatformHost : IPlatformHost
{
    private readonly LinuxUiDispatcher _dispatcher = new();
    private readonly ConcurrentDictionary<string, LinuxWindowHandle> _windows = new(StringComparer.Ordinal);
    private GCHandle _selfHandle;
    private nint _wkContext;
    private int _exitCode;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="LinuxPlatformHost"/> class.</summary>
    public LinuxPlatformHost()
    {
        LinuxLibraryResolver.EnsureRegistered();
        Menus = new LinuxMenuService();
        Dialogs = new LinuxDialogService();
        Tray = new LinuxTrayService();
        Clipboard = new LinuxClipboardService();
        Screens = new LinuxScreenService();
    }

    /// <inheritdoc />
    public string PlatformName => "Linux.WebKit2GTK";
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
    public WindowTheme SystemTheme => LinuxGtkInterop.IsDarkTheme() != 0 ? WindowTheme.Dark : WindowTheme.Light;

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

        var win = new LinuxWindowHandle(_dispatcher, _wkContext, windowId, options);
        _windows[windowId] = win;
        win.Closed += (_, _) => _windows.TryRemove(windowId, out _);
        return win;
    }

    /// <inheritdoc />
    public Task<int> RunAsync(CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var uiThread = new Thread(() => RunGtkLoop(tcs, ct)) { Name = "Cails.Linux.GtkUiThread", IsBackground = false };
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
            if (!args.Cancel)
            {
                foreach (var win in _windows.Values.ToArray()) { win.Close(); }
                LinuxGtkInterop.QuitLoop();
            }
        });
    }

    private void RunGtkLoop(TaskCompletionSource<int> tcs, CancellationToken ct)
    {
        try
        {
            var enableSandbox = LinuxGpuCompatibility.ConfigureAndCheckWebKitSandbox();
            if (LinuxGtkInterop.TryInit() == 0)
            {
                tcs.TrySetException(new InvalidOperationException("Failed to initialize GTK 3 display (check DISPLAY / WAYLAND_DISPLAY)."));
                return;
            }

            _dispatcher.BindCurrentThread();
            _selfHandle = GCHandle.Alloc(this);
            _wkContext = LinuxWebKitInterop.CreateContext(enableSandbox ? 1 : 0, &OnSchemeRequest, GCHandle.ToIntPtr(_selfHandle));

            using var ctReg = ct.Register(() => RequestShutdown(0));
            _dispatcher.Post(() => Ready?.Invoke(this, EventArgs.Empty));
            LinuxGtkInterop.RunLoop();
            _dispatcher.MarkLoopStopped();
            tcs.TrySetResult(Volatile.Read(ref _exitCode));
        }
        catch (Exception ex) { tcs.TrySetException(ex); }
        finally
        {
            if (_wkContext != 0) { LinuxWebKitInterop.DestroyContext(_wkContext); _wkContext = 0; }
            if (_selfHandle.IsAllocated) { _selfHandle.Free(); }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSchemeRequest(nint schemeReq, byte* methodPtr, byte* uriPtr, nint userData)
    {
        if (GCHandle.FromIntPtr(userData).Target is not LinuxPlatformHost host)
        {
            LinuxSchemeRequestBridge.FinishRaw(schemeReq, 500, "text/plain", Encoding.UTF8.GetBytes("Host disposed"), null, null);
            return;
        }

        LinuxSchemeRequestBridge.Dispatch(schemeReq, methodPtr, uriPtr, host._windows.Values.FirstOrDefault(), host._dispatcher);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) { RequestShutdown(0); }
        return ValueTask.CompletedTask;
    }
}
