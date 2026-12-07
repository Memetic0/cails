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
    private readonly LinuxMenuService _menus;
    private GCHandle _selfHandle;
    private nint _wkContext;
    private int _exitCode;
    private int _shutdownRequested;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="LinuxPlatformHost"/> class.</summary>
    public LinuxPlatformHost()
    {
        LinuxLibraryResolver.EnsureRegistered();
        _menus = new LinuxMenuService(_dispatcher, () => _windows.Values);
        Menus = _menus;
        Dialogs = new LinuxDialogService(_dispatcher);
        Tray = new LinuxTrayService(_dispatcher);
        Clipboard = new LinuxClipboardService(_dispatcher);
        Screens = new LinuxScreenService(_dispatcher);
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
    internal void SetPreferDarkThemeForTest(bool preferDark) { _dispatcher.VerifyAccess(); LinuxDesktopInterop.SetPreferDarkThemeForTest(preferDark ? 1 : 0); }

    /// <inheritdoc />
    public IWindowHandle CreateWindow(string windowId, WindowOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _dispatcher.VerifyAccess();
        var win = new LinuxWindowHandle(_dispatcher, _wkContext, windowId, options);
        _windows[windowId] = win;
        _menus.AttachToWindow(win);
        win.Closed += (_, _) => _windows.TryRemove(windowId, out _);
        return win;
    }

    /// <inheritdoc />
    public Task<int> RunAsync(CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        LinuxGtkThread.Enqueue(() => RunGtkLoop(tcs, ct));
        return tcs.Task;
    }

    /// <inheritdoc />
    public void RequestShutdown(int exitCode = 0)
    {
        Volatile.Write(ref _exitCode, exitCode);
        if (Interlocked.Exchange(ref _shutdownRequested, 1) != 0) { return; }
        _dispatcher.Post(() =>
        {
            var args = new BeforeQuitEventArgs();
            BeforeQuit?.Invoke(this, args);
            if (!args.Cancel) { foreach (var win in _windows.Values.ToArray()) { win.Close(); } LinuxGtkInterop.QuitLoop(); }
            else { Volatile.Write(ref _shutdownRequested, 0); }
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
            LinuxDesktopInterop.WatchTheme(&OnThemeChanged, GCHandle.ToIntPtr(_selfHandle));

            using var ctReg = ct.Register(() => RequestShutdown(0));
            _dispatcher.Post(() => Ready?.Invoke(this, EventArgs.Empty));
            LinuxGtkInterop.RunLoop();
            _dispatcher.MarkLoopStopped();
            tcs.TrySetResult(Volatile.Read(ref _exitCode));
        }
        catch (Exception ex) { tcs.TrySetException(ex); }
        finally
        {
            LinuxDesktopInterop.WatchTheme(null, 0);
            if (_wkContext != 0) { LinuxWebKitInterop.DestroyContext(_wkContext); _wkContext = 0; }
            if (_selfHandle.IsAllocated) { _selfHandle.Free(); }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSchemeRequest(nint schemeReq, nint webViewPtr, byte* methodPtr, byte* uriPtr, nint userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is not LinuxPlatformHost host)
            {
                LinuxSchemeRequestBridge.FinishRaw(schemeReq, 500, "text/plain", Encoding.UTF8.GetBytes("Host disposed"), null, null);
                return;
            }

            var target = (webViewPtr != 0 ? host._windows.Values.FirstOrDefault(w => w.NativeWebView == webViewPtr) : null)
                ?? host._windows.Values.FirstOrDefault();
            LinuxSchemeRequestBridge.Dispatch(schemeReq, methodPtr, uriPtr, target, host._dispatcher);
        }
        catch { LinuxSchemeRequestBridge.TryFinishFault(schemeReq); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnThemeChanged(int isDark, nint userData)
    {
        try { if (GCHandle.FromIntPtr(userData).Target is LinuxPlatformHost host) { host.NotifyThemeChanged(isDark != 0 ? WindowTheme.Dark : WindowTheme.Light); } }
        catch { /* Never unwind across native GTK frames. */ }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) { RequestShutdown(0); }
        return ValueTask.CompletedTask;
    }
}
