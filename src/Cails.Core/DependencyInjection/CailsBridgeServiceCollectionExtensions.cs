using System.Text.Json.Serialization;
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
using Cails.Core.Events;
using Cails.Core.Security;
using Cails.Core.Security.Types;
using Microsoft.Extensions.DependencyInjection;

namespace Cails.Core.DependencyInjection;

/// <summary>
/// Dependency injection registration extensions wiring the in-memory Cails asset pipeline, security guards,
/// event bus, and RPC bridge into a <see cref="IServiceCollection"/>.
/// </summary>
public static class CailsBridgeServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Cails in-memory asset pipeline, binary blob store, RPC router, event bus, and security policies.
    /// </summary>
    /// <param name="services">Target service collection.</param>
    /// <param name="assetProvider">Static asset provider (e.g., <see cref="InMemoryAssetProvider"/>).</param>
    /// <param name="configureSecurity">Optional callback to customize <see cref="CailsSecurityOptions"/>.</param>
    /// <param name="configureAssets">Optional callback to customize <see cref="AssetPipelineOptions"/>.</param>
    /// <param name="configureBlobs">Optional callback to customize <see cref="BlobStoreOptions"/>.</param>
    public static IServiceCollection AddCailsBridge(
        this IServiceCollection services,
        IAssetProvider assetProvider,
        Action<CailsSecurityOptions>? configureSecurity = null,
        Action<AssetPipelineOptions>? configureAssets = null,
        Action<BlobStoreOptions>? configureBlobs = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assetProvider);

        var securityOptions = new CailsSecurityOptions();
        configureSecurity?.Invoke(securityOptions);

        var assetOptions = new AssetPipelineOptions { IsDevelopment = securityOptions.IsDevelopment };
        configureAssets?.Invoke(assetOptions);

        var blobOptions = new BlobStoreOptions();
        configureBlobs?.Invoke(blobOptions);

        services.AddSingleton(securityOptions);
        services.AddSingleton(assetOptions);
        services.AddSingleton(blobOptions);
        services.AddSingleton(assetProvider);
        services.AddSingleton<IBlobStore>(sp => new BlobStore(sp.GetRequiredService<BlobStoreOptions>(), sp.GetService<TimeProvider>()));
        services.AddSingleton<IAssetMiddleware, BlobAssetMiddleware>();
        services.AddSingleton<IAssetPipeline>(sp => new AssetPipeline(
            sp.GetRequiredService<IAssetProvider>(),
            sp.GetRequiredService<AssetPipelineOptions>(),
            sp.GetServices<IAssetMiddleware>()));

        services.AddSingleton<IServiceInvokerRegistrar, CailsDesktopRpcRegistrar>();
        services.AddSingleton<DesktopEventForwarder>();
        services.AddSingleton<IServiceInvokerRegistry>(sp => new ServiceInvokerRegistry(sp.GetServices<IServiceInvokerRegistrar>()));
        services.AddSingleton<IActiveCallTracker, ActiveCallTracker>();
        services.AddSingleton<IBridgeExceptionMapper>(sp => new BridgeExceptionMapper(
            sp.GetRequiredService<CailsSecurityOptions>(),
            sp.GetServices<JsonSerializerContext>()));
        services.AddSingleton<IStreamDispatcher, StreamDispatcher>();
        services.AddSingleton<IRpcRouter, RpcRouter>();
        services.AddSingleton<IBridgeSecurityGuard, BridgeSecurityGuard>();
        services.AddSingleton<INavigationPolicy, NavigationPolicy>();
        services.AddSingleton<IEventBus, EventBus>();
        services.AddSingleton<IBridgeHost, BridgeHost>();
        return services;
    }
}
