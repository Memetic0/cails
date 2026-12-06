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
using Cails.Platform.Mock.Clipboard;
using Cails.Platform.Mock.Dialogs;
using Cails.Platform.Mock.Dispatching;
using Cails.Platform.Mock.Menus;
using Cails.Platform.Mock.Screens;
using Cails.Platform.Mock.Tray;
using Cails.Platform.Mock.Windowing;

namespace Cails.Platform.Mock.Hosting;

/// <summary>
/// Headless, deterministic implementation of <see cref="IPlatformHost"/> for cross-platform CI testing.
/// </summary>
public sealed class MockPlatformHost : IPlatformHost
{
    private readonly MockUiDispatcher _dispatcher;
    private readonly TaskCompletionSource<int> _shutdownTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _disposed;
    private WindowTheme _systemTheme = WindowTheme.Dark;

    /// <summary>
    /// Initializes a new instance of the <see cref="MockPlatformHost"/> class.
    /// </summary>
    /// <param name="strictThreadCheck">Whether UI-thread affinity violations throw <see cref="InvalidOperationException"/>.</param>
    public MockPlatformHost(bool strictThreadCheck = true)
    {
        _dispatcher = new MockUiDispatcher(strictThreadCheck);
        MockMenus = new MockMenuService(_dispatcher);
        MockDialogs = new MockDialogService(_dispatcher);
        MockTray = new MockTrayService(_dispatcher);
        MockClipboard = new MockClipboardService(_dispatcher);
        MockScreens = new MockScreenService();
    }

    /// <inheritdoc />
    public string PlatformName => "Mock.Headless";

    /// <inheritdoc />
    public IUiDispatcher Dispatcher => _dispatcher;

    /// <summary>Gets the concrete <see cref="MockUiDispatcher"/> instance.</summary>
    public MockUiDispatcher MockDispatcher => _dispatcher;

    /// <inheritdoc />
    public IMenuService Menus => MockMenus;

    /// <inheritdoc />
    public IDialogService Dialogs => MockDialogs;

    /// <inheritdoc />
    public ITrayService Tray => MockTray;

    /// <inheritdoc />
    public IClipboardService Clipboard => MockClipboard;

    /// <inheritdoc />
    public IScreenService Screens => MockScreens;

    /// <summary>Gets the mock menu service.</summary>
    public MockMenuService MockMenus { get; }

    /// <summary>Gets the mock dialog service.</summary>
    public MockDialogService MockDialogs { get; }

    /// <summary>Gets the mock tray service.</summary>
    public MockTrayService MockTray { get; }

    /// <summary>Gets the mock clipboard service.</summary>
    public MockClipboardService MockClipboard { get; }

    /// <summary>Gets the mock screen service.</summary>
    public MockScreenService MockScreens { get; }

    /// <inheritdoc />
    public WindowTheme SystemTheme => _systemTheme;

    /// <inheritdoc />
    public event EventHandler? Ready;

    /// <inheritdoc />
    public event EventHandler<SecondInstanceEventArgs>? SecondInstanceLaunched;

    /// <inheritdoc />
    public event EventHandler<BeforeQuitEventArgs>? BeforeQuit;

    /// <inheritdoc />
    public event EventHandler<ThemeChangedEventArgs>? ThemeChanged;

    /// <inheritdoc />
    public IWindowHandle CreateWindow(string windowId, WindowOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _dispatcher.VerifyAccess();

        return new MockWindowHandle(_dispatcher, MockScreens, windowId, options);
    }

    /// <inheritdoc />
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        using var ctReg = ct.Register(() => RequestShutdown(0));
        await _dispatcher.InvokeAsync(() => Ready?.Invoke(this, EventArgs.Empty), ct).ConfigureAwait(false);
        return await _shutdownTcs.Task.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void RequestShutdown(int exitCode = 0)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            _shutdownTcs.TrySetResult(exitCode);
            return;
        }

        _dispatcher.Post(() =>
        {
            var args = new BeforeQuitEventArgs();
            BeforeQuit?.Invoke(this, args);
            if (!args.Cancel)
            {
                _shutdownTcs.TrySetResult(exitCode);
            }
        });
    }

    /// <summary>Simulates a second application launch forwarding CLI arguments into the platform host.</summary>
    public void SimulateSecondInstance(IReadOnlyList<string> args, string? workingDirectory = null)
        => SecondInstanceLaunched?.Invoke(this, new SecondInstanceEventArgs(args, workingDirectory ?? Environment.CurrentDirectory));

    /// <summary>Simulates an operating system theme change event.</summary>
    public void SimulateThemeChange(WindowTheme theme)
    {
        _systemTheme = theme;
        ThemeChanged?.Invoke(this, new ThemeChangedEventArgs(theme));
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        _shutdownTcs.TrySetResult(0);
        _dispatcher.Dispose();
        return ValueTask.CompletedTask;
    }
}
