using System.Diagnostics.CodeAnalysis;
using Cails.Core.Mediator;
using Cails.Core.Mediator.Types;
using Cails.Core.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cails.Core.DependencyInjection;

/// <summary>
/// Dependency injection extensions for registering the zero-reflection Cails <see cref="IMediator"/>,
/// request/stream/notification handlers, pipeline behaviors, and binary Protobuf notification codecs.
/// </summary>
public static class CailsMediatorServiceCollectionExtensions
{
    /// <summary>Registers the Cails <see cref="IMediator"/> and its <see cref="IMediatorRegistry"/>.</summary>
    public static IServiceCollection AddCailsMediator(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IMediatorRegistry>(sp => new MediatorRegistry(
            sp.GetServices<IMediatorRegistrar>(),
            sp.GetServices<INotificationProtoCodec>()));
        services.TryAddSingleton<IMediator>(sp => new CailsMediator(
            sp,
            sp.GetRequiredService<IMediatorRegistry>(),
            sp.GetService<IWindowManager>()));
        return services;
    }

    /// <summary>Registers a request handler and its reflection-free AOT dispatch delegate.</summary>
    public static IServiceCollection AddMediatorRequestHandler<TRequest, TResponse, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TRequest : IRequest<TResponse>
        where THandler : class, IRequestHandler<TRequest, TResponse>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddCailsMediator();
        services.Add(new ServiceDescriptor(typeof(IRequestHandler<TRequest, TResponse>), typeof(THandler), lifetime));
        services.AddSingleton<IMediatorRegistrar>(new DelegateMediatorRegistrar(static r => r.RegisterRequest<TRequest, TResponse>()));
        return services;
    }

    /// <summary>Registers a streaming request handler and its reflection-free AOT dispatch delegate.</summary>
    public static IServiceCollection AddMediatorStreamHandler<TRequest, TItem, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TRequest : IStreamRequest<TItem>
        where THandler : class, IStreamRequestHandler<TRequest, TItem>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddCailsMediator();
        services.Add(new ServiceDescriptor(typeof(IStreamRequestHandler<TRequest, TItem>), typeof(THandler), lifetime));
        services.AddSingleton<IMediatorRegistrar>(new DelegateMediatorRegistrar(static r => r.RegisterStream<TRequest, TItem>()));
        return services;
    }

    /// <summary>Registers a notification handler (multiple handlers may be registered for the same notification type).</summary>
    public static IServiceCollection AddMediatorNotificationHandler<TNotification, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TNotification : INotification
        where THandler : class, INotificationHandler<TNotification>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddCailsMediator();
        services.Add(new ServiceDescriptor(typeof(INotificationHandler<TNotification>), typeof(THandler), lifetime));
        return services;
    }

    /// <summary>Registers a middleware <see cref="IPipelineBehavior{TRequest, TResponse}"/>.</summary>
    public static IServiceCollection AddMediatorBehavior<TRequest, TResponse, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TBehavior>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TRequest : IRequest<TResponse>
        where TBehavior : class, IPipelineBehavior<TRequest, TResponse>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddCailsMediator();
        services.Add(new ServiceDescriptor(typeof(IPipelineBehavior<TRequest, TResponse>), typeof(TBehavior), lifetime));
        return services;
    }
}
