using Cails.Core.Bridge.Hosting;
using Cails.Core.Diagnostics;
using Cails.Core.Hosting.Types;
using Cails.Core.Lifecycle;
using Cails.Core.Lifecycle.Types;
using Cails.Core.SingleInstance;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Clipboard;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Tray;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cails.Core.Hosting;

/// <summary>Root Cails desktop application host coordinating DI, lifecycle, single-instance locking, and windows.</summary>
public sealed class CailsApp : ICailsApp
{
    private readonly ServiceProvider _serviceProvider;
    private readonly IAppStateMachine _stateMachine;
    private readonly ILifecycleHookRegistry _hooks;
    private readonly WindowManager _windowManager;
    private readonly string[] _args;
    private readonly Func<CailsAppOptions, ISingleInstanceCoordinator> _singleInstanceFactory;
    private ISingleInstanceCoordinator? _singleInstance;

    internal CailsApp(
        ServiceProvider serviceProvider, IConfiguration configuration, ILogger<CailsApp> logger,
        IPlatformHost platform, CailsAppOptions options, IAppStateMachine stateMachine,
        ILifecycleHookRegistry hooks, WindowManager windowManager, string[] args,
        Func<CailsAppOptions, ISingleInstanceCoordinator>? singleInstanceFactory = null)
    {
        _serviceProvider = serviceProvider; Configuration = configuration; Logger = logger;
        Platform = platform; Options = options; _stateMachine = stateMachine;
        _hooks = hooks; _windowManager = windowManager; _args = args;
        _singleInstanceFactory = singleInstanceFactory
            ?? (static opts => new SingleInstanceCoordinator(opts.ApplicationId, opts.SingleInstanceSocketDirectory));

        _stateMachine.StateChanged += (_, next) => { Logger.StateTransitioned(next); StateChanged?.Invoke(this, next); };
    }

    /// <summary>Creates a new <see cref="CailsAppBuilder"/> initialized with optional CLI arguments and base path.</summary>
    public static CailsAppBuilder CreateBuilder(string[]? args = null, string? basePath = null) => new(args, basePath);

    /// <inheritdoc />
    public CailsAppState State => _stateMachine.Current;
    /// <inheritdoc />
    public IServiceProvider Services => _serviceProvider;
    /// <inheritdoc />
    public IConfiguration Configuration { get; }
    /// <summary>Gets the host logger.</summary>
    public ILogger<CailsApp> Logger { get; }
    /// <inheritdoc />
    public IPlatformHost Platform { get; }
    /// <inheritdoc />
    public IUiDispatcher Dispatcher => Platform.Dispatcher;
    /// <inheritdoc />
    public CailsAppOptions Options { get; }
    /// <inheritdoc />
    public IWindowManager Windows => _windowManager;
    /// <inheritdoc />
    public IMenuService Menus => Platform.Menus;
    /// <inheritdoc />
    public IDialogService Dialogs => Platform.Dialogs;
    /// <inheritdoc />
    public ITrayService Tray => Platform.Tray;
    /// <inheritdoc />
    public IClipboardService Clipboard => Platform.Clipboard;
    /// <inheritdoc />
    public IScreenService Screens => Platform.Screens;
    /// <inheritdoc />
    public event EventHandler<CailsAppState>? StateChanged;
    /// <inheritdoc />
    public event EventHandler<SecondInstanceEventArgs>? SecondInstanceLaunched;

    /// <summary>Registers an asynchronous hook invoked before the platform event loop starts.</summary>
    public CailsApp OnStartup(Func<CancellationToken, ValueTask> hook) { _hooks.AddStartup(hook); return this; }
    /// <summary>Registers an asynchronous hook invoked once the platform backend signals readiness.</summary>
    public CailsApp OnReady(Func<CancellationToken, ValueTask> hook) { _hooks.AddReady(hook); return this; }
    /// <summary>Registers an asynchronous hook invoked during graceful shutdown before DI disposal.</summary>
    public CailsApp OnShutdown(Func<CancellationToken, ValueTask> hook) { _hooks.AddShutdown(hook); return this; }
    /// <inheritdoc />
    public void Quit(int exitCode = 0) => Platform.RequestShutdown(exitCode);

    /// <inheritdoc />
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        _stateMachine.EnsureState(CailsAppState.Initialized);
        if (Options.SingleInstance && !await TryAcquirePrimaryInstanceAsync(ct).ConfigureAwait(false))
        {
            Logger.SecondaryInstanceForwarded(_args.Length);
            await DisposeAsync().ConfigureAwait(false);
            return 0;
        }

        Logger.HostStarting(Options.ApplicationName, Options.ApplicationId, Platform.PlatformName);
        _ = _serviceProvider.GetService<IBridgeHost>();
        Platform.SecondInstanceLaunched += OnSecondInstanceForwarded;

        using var readyCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Task? readyTask = null;
        var readyFailed = 0;
        void HandlePlatformReady(object? sender, EventArgs e)
            => readyTask ??= HandleReadyAsync(() => Volatile.Write(ref readyFailed, 1), readyCts.Token);
        Platform.Ready += HandlePlatformReady;

        int exitCode;
        try
        {
            await _hooks.RunStartupAsync(ct).ConfigureAwait(false);
            exitCode = await Platform.RunAsync(ct).ConfigureAwait(false);
            if (readyTask is not null) { await readyTask.ConfigureAwait(false); }
            if (Volatile.Read(ref readyFailed) != 0 && exitCode == 0) { exitCode = 1; }
        }
        finally
        {
            Platform.Ready -= HandlePlatformReady;
            Platform.SecondInstanceLaunched -= OnSecondInstanceForwarded;
            await readyCts.CancelAsync().ConfigureAwait(false);
            if (readyTask is { IsCompleted: false })
            {
                try { await readyTask.WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false); } catch { }
            }

            _stateMachine.TransitionTo(CailsAppState.Stopping);
            await _windowManager.CloseAllAsync(CancellationToken.None).ConfigureAwait(false);
            await _hooks.RunShutdownAsync(CancellationToken.None).ConfigureAwait(false);
            await DisposeAsync().ConfigureAwait(false);
        }

        Logger.HostStopped(exitCode);
        return exitCode;
    }

    private Task<bool> TryAcquirePrimaryInstanceAsync(CancellationToken ct)
    {
        _singleInstance = _singleInstanceFactory(Options);
        _singleInstance.SecondInstanceReceived += OnSecondInstanceForwarded;
        return _singleInstance.TryAcquireOrForwardAsync(_args, Environment.CurrentDirectory, ct);
    }

    private async Task HandleReadyAsync(Action onFailed, CancellationToken ct)
    {
        try
        {
            _stateMachine.TransitionTo(CailsAppState.Ready);
            await _hooks.RunReadyAsync(ct).ConfigureAwait(false);
            if (!ct.IsCancellationRequested) { _stateMachine.TransitionTo(CailsAppState.Running); }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { Logger.ReadyHookFailed(ex); onFailed(); Platform.RequestShutdown(1); }
    }

    private void OnSecondInstanceForwarded(object? sender, SecondInstanceEventArgs e)
        => SecondInstanceLaunched?.Invoke(this, e);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (State == CailsAppState.Disposed) { return; }
        if (_singleInstance is not null)
        {
            _singleInstance.SecondInstanceReceived -= OnSecondInstanceForwarded;
            await _singleInstance.DisposeAsync().ConfigureAwait(false);
            _singleInstance = null;
        }
        await _serviceProvider.DisposeAsync().ConfigureAwait(false);
        await Platform.DisposeAsync().ConfigureAwait(false);
        _stateMachine.TransitionTo(CailsAppState.Disposed);
    }
}
