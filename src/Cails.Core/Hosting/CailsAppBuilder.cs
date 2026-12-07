using System.Diagnostics.CodeAnalysis;
using Cails.Core.Bridge.Hosting;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting.Types;
using Cails.Core.Lifecycle;
using Cails.Core.Security.Types;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cails.Core.Hosting;

/// <summary>
/// Builder for configuring dependency injection, configuration, logging, platform backend, and options
/// for a <see cref="CailsApp"/>.
/// </summary>
public sealed class CailsAppBuilder
{
    private readonly string[] _args;
    private IPlatformHost? _platformInstance;
    private Func<IServiceProvider, IPlatformHost>? _platformFactory;

    internal CailsAppBuilder(string[]? args, string? basePath = null)
    {
        _args = args ?? [];

        Configuration = new ConfigurationManager();
        var contentRoot = string.IsNullOrWhiteSpace(basePath) ? AppContext.BaseDirectory : basePath;
        Configuration.SetBasePath(contentRoot);
        Configuration.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);
        Configuration.AddEnvironmentVariables(prefix: "CAILS_");
        if (_args.Length > 0)
        {
            Configuration.AddCommandLine(_args);
        }

        Services = new ServiceCollection();
        Services.AddSingleton<IConfiguration>(Configuration);

        Logging = new SimpleLoggingBuilder(Services);
        Services.AddLogging(builder =>
        {
            builder.AddConfiguration(Configuration.GetSection("Logging"));
            builder.AddSimpleConsole();
        });

        Options = new CailsAppOptions();
        CailsOptionsConfigurationReader.Apply(Configuration, Options);
    }

    /// <summary>
    /// Gets the application's dependency injection service collection.
    /// </summary>
    public IServiceCollection Services { get; }

    /// <summary>
    /// Gets the application's configuration manager.
    /// </summary>
    public ConfigurationManager Configuration { get; }

    /// <summary>
    /// Gets the logging builder used to configure structured log providers and filters.
    /// </summary>
    public ILoggingBuilder Logging { get; }

    /// <summary>
    /// Gets the mutable application options (pre-populated from configuration).
    /// </summary>
    public CailsAppOptions Options { get; }

    /// <summary>
    /// Configures the builder to use a specific pre-created <see cref="IPlatformHost"/> instance.
    /// </summary>
    /// <param name="platformHost">The platform host implementation.</param>
    public CailsAppBuilder UsePlatform(IPlatformHost platformHost)
    {
        ArgumentNullException.ThrowIfNull(platformHost);
        _platformInstance = platformHost;
        _platformFactory = null;
        return this;
    }

    /// <summary>
    /// Configures the builder to resolve a platform host of type <typeparamref name="THost"/> from DI.
    /// </summary>
    /// <typeparam name="THost">Concrete platform host implementation type.</typeparam>
    public CailsAppBuilder UsePlatform<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THost>()
        where THost : class, IPlatformHost
    {
        Services.AddSingleton<THost>();
        _platformInstance = null;
        _platformFactory = sp => sp.GetRequiredService<THost>();
        return this;
    }

    /// <summary>
    /// Builds and returns the configured <see cref="CailsApp"/> instance.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown if no platform host has been registered.</exception>
    public CailsApp Build()
    {
        if (_platformInstance is null && _platformFactory is null)
        {
            throw new InvalidOperationException(
                "No IPlatformHost has been registered. Call builder.UsePlatform(...) before Build().");
        }

        CailsOptionsConfigurationReader.Apply(Configuration, Options, onlyIfUnset: true);
        Services.AddSingleton(Options);

        if (_platformInstance is not null)
        {
            Services.AddSingleton(_platformInstance);
        }
        else if (_platformFactory is not null)
        {
            Services.AddSingleton(_platformFactory);
        }

        Services.AddSingleton(sp => sp.GetRequiredService<IPlatformHost>().Dispatcher);
        Services.AddSingleton(sp => sp.GetRequiredService<IPlatformHost>().Menus);
        Services.AddSingleton(sp => sp.GetRequiredService<IPlatformHost>().Dialogs);
        Services.AddSingleton(sp => sp.GetRequiredService<IPlatformHost>().Tray);
        Services.AddSingleton(sp => sp.GetRequiredService<IPlatformHost>().Clipboard);
        Services.AddSingleton(sp => sp.GetRequiredService<IPlatformHost>().Screens);
        Services.AddSingleton(sp => new WindowManager(
            sp.GetRequiredService<IPlatformHost>(),
            Options.QuitOnLastWindowClosed,
            Options.DevWindowBoundsFile,
            sp.GetService<CailsSecurityOptions>()));
        Services.AddSingleton<IWindowManager>(sp => sp.GetRequiredService<WindowManager>());

        var serviceProvider = Services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        _ = serviceProvider.GetService<IBridgeHost>();

        var platform = serviceProvider.GetRequiredService<IPlatformHost>();
        var logger = serviceProvider.GetRequiredService<ILogger<CailsApp>>();
        var windowManager = serviceProvider.GetRequiredService<WindowManager>();

        return new CailsApp(
            serviceProvider,
            Configuration,
            logger,
            platform,
            Options,
            new AppStateMachine(),
            new LifecycleHookRegistry(),
            windowManager,
            _args);
    }
}
