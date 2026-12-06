using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Cails.Core.DependencyInjection;

/// <summary>
/// Dependency injection registration helpers for Cails services.
/// </summary>
public static class CailsServiceCollectionExtensions
{
    /// <summary>
    /// Registers a Cails service type with the dependency injection container in an AOT-safe manner.
    /// </summary>
    /// <typeparam name="TService">Concrete service type to register.</typeparam>
    /// <param name="services">Target service collection.</param>
    /// <param name="lifetime">DI service lifetime (defaults to <see cref="ServiceLifetime.Singleton"/>).</param>
    /// <returns>The updated <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection AddCailsService<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(
        this IServiceCollection services,
        ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : class
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Add(new ServiceDescriptor(typeof(TService), typeof(TService), lifetime));
        return services;
    }
}
