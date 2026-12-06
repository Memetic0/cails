using System.Collections.Concurrent;

namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// Default thread-safe <see cref="IServiceInvokerRegistry"/> indexed by canonical gRPC path (<c>/Service/Method</c>).
/// </summary>
public sealed class ServiceInvokerRegistry : IServiceInvokerRegistry
{
    private readonly ConcurrentDictionary<string, IServiceMethodInvoker> _invokers = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceInvokerRegistry"/> class and applies any DI-supplied registrars.
    /// </summary>
    public ServiceInvokerRegistry(IEnumerable<IServiceInvokerRegistrar>? registrars = null)
    {
        if (registrars is null) { return; }
        foreach (var registrar in registrars)
        {
            registrar.Register(this);
        }
    }

    /// <inheritdoc />
    public void Register(IServiceMethodInvoker invoker)
    {
        ArgumentNullException.ThrowIfNull(invoker);
        if (!_invokers.TryAdd(invoker.GrpcPath, invoker))
        {
            throw new InvalidOperationException($"gRPC method '{invoker.GrpcPath}' is already registered.");
        }
    }

    /// <inheritdoc />
    public bool TryGet(string serviceName, string methodName, out IServiceMethodInvoker? invoker)
        => _invokers.TryGetValue($"/{serviceName}/{methodName}", out invoker);

    /// <inheritdoc />
    public bool TryGetByPath(string grpcPath, out IServiceMethodInvoker? invoker)
    {
        if (string.IsNullOrWhiteSpace(grpcPath))
        {
            invoker = null;
            return false;
        }

        var normalized = grpcPath.StartsWith('/') ? grpcPath : "/" + grpcPath;
        return _invokers.TryGetValue(normalized, out invoker);
    }
}
