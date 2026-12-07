using Cails.Assets.Blobs;
using Cails.Assets.Blobs.Types;
using Cails.Assets.Middleware;
using Cails.Assets.Pipeline;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Core.Bridge.Cancellation;
using Cails.Core.Bridge.Errors;
using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Routing;
using Cails.Core.Bridge.Streaming;
using Cails.Core.Desktop;
using Cails.Core.Hosting.Types;
using Cails.Core.Mediator;
using Cails.Core.Security;
using Cails.Core.Security.Types;
using Microsoft.Extensions.DependencyInjection;

namespace Cails.Core.DependencyInjection;

/// <summary>
/// Dependency injection registration extensions wiring the in-memory Cails asset pipeline, security guards,
/// first-party Mediator, and binary Protobuf gRPC bridge into an <see cref="IServiceCollection"/>.
/// </summary>
public static class CailsBridgeServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Cails bridge using the auto-discovered embedded asset provider (falling back to <c>wwwroot</c> on disk or empty in-memory).
    /// </summary>
    public static IServiceCollection AddCailsBridge(
        this IServiceCollection services,
        Action<CailsSecurityOptions>? configureSecurity = null,
        Action<AssetPipelineOptions>? configureAssets = null,
        Action<BlobStoreOptions>? configureBlobs = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var provider = ResolveDefaultAssetProvider();
        return services.AddCailsBridge(provider, configureSecurity, configureAssets, configureBlobs);
    }

    /// <summary>
    /// Registers the Cails in-memory asset pipeline, binary blob store, binary gRPC router, Mediator, and security policies.
    /// </summary>
    public static IServiceCollection AddCailsBridge(
        this IServiceCollection services,
        IAssetProvider assetProvider,
        Action<CailsSecurityOptions>? configureSecurity = null,
        Action<AssetPipelineOptions>? configureAssets = null,
        Action<BlobStoreOptions>? configureBlobs = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assetProvider);

        var blobOptions = new BlobStoreOptions();
        configureBlobs?.Invoke(blobOptions);

        services.AddSingleton(sp =>
        {
            var securityOptions = new CailsSecurityOptions();
            var appOptions = sp.GetService<CailsAppOptions>();
            var allowDev = appOptions?.AllowDevServerOverride ?? DevOverridePolicy.IsEntryAssemblyDebugBuild();
            if (allowDev)
            {
                if (DevOverridePolicy.IsLoopbackHttpUri(appOptions?.DevServerUri))
                {
                    DevOverridePolicy.ApplySecurityOverrides(securityOptions, appOptions!.DevServerUri!);
                }
                else if (DevOverridePolicy.IsLoopbackHttpUri(Environment.GetEnvironmentVariable("CAILS_DEV_URL"), out var envDevUri))
                {
                    DevOverridePolicy.ApplySecurityOverrides(securityOptions, envDevUri);
                }
            }

            configureSecurity?.Invoke(securityOptions);
            return securityOptions;
        });

        services.AddSingleton(sp =>
        {
            var securityOptions = sp.GetRequiredService<CailsSecurityOptions>();
            var assetOptions = new AssetPipelineOptions { IsDevelopment = securityOptions.IsDevelopment };
            configureAssets?.Invoke(assetOptions);
            return assetOptions;
        });

        services.AddSingleton(blobOptions);
        services.AddSingleton(assetProvider);
        services.AddSingleton<IBlobStore>(sp => new BlobStore(sp.GetRequiredService<BlobStoreOptions>(), sp.GetService<TimeProvider>()));
        services.AddSingleton<IAssetMiddleware, BlobAssetMiddleware>();
        services.AddSingleton<IAssetPipeline>(sp => new AssetPipeline(
            sp.GetRequiredService<IAssetProvider>(),
            sp.GetRequiredService<AssetPipelineOptions>(),
            sp.GetServices<IAssetMiddleware>()));

        services.AddCailsMediator();
        services.AddSingleton<INotificationProtoCodec>(DesktopProtoCodecs.CreateFileDropCodec());
        services.AddSingleton<INotificationProtoCodec>(DesktopProtoCodecs.CreateThemeCodec());
        services.AddSingleton<IServiceInvokerRegistrar, CailsDesktopRpcRegistrar>();
        services.AddSingleton<DesktopEventForwarder>();
        services.AddSingleton<IServiceInvokerRegistry>(sp => new ServiceInvokerRegistry(sp.GetServices<IServiceInvokerRegistrar>()));
        services.AddSingleton<IActiveCallTracker, ActiveCallTracker>();
        services.AddSingleton<IBridgeExceptionMapper>(sp => new BridgeExceptionMapper(
            sp.GetRequiredService<CailsSecurityOptions>(),
            sp.GetServices<IProtoDetailsCodec>()));
        services.AddSingleton<IStreamDispatcher, StreamDispatcher>();
        services.AddSingleton<IRpcRouter, RpcRouter>();
        services.AddSingleton<IBridgeSecurityGuard, BridgeSecurityGuard>();
        services.AddSingleton<INavigationPolicy, NavigationPolicy>();
        services.AddSingleton<IBridgeHost, BridgeHost>();
        return services;
    }

    private static IAssetProvider ResolveDefaultAssetProvider()
    {
        if (EmbeddedAssetRegistry.TryCreate() is { } embedded)
        {
            return embedded;
        }

        var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        return Directory.Exists(wwwroot)
            ? new PhysicalDirectoryAssetProvider(wwwroot)
            : new InMemoryAssetProvider([]);
    }
}
