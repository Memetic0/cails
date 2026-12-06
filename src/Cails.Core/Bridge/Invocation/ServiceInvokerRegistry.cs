using System.Collections.Concurrent;

namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// Default thread-safe <see cref="IServiceInvokerRegistry"/> implementation.
/// </summary>
public sealed class ServiceInvokerRegistry : IServiceInvokerRegistry
{
    private readonly ConcurrentDictionary<string, IServiceMethodInvoker> _invokers = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public void Register(IServiceMethodInvoker invoker)
    {
        ArgumentNullException.ThrowIfNull(invoker);
        var key = BuildKey(invoker.ServiceName, invoker.MethodName);
        if (!_invokers.TryAdd(key, invoker))
        {
            throw new InvalidOperationException(
                $"Service method '{invoker.ServiceName}.{invoker.MethodName}' is already registered.");
        }
    }

    /// <inheritdoc />
    public bool TryGet(string serviceName, string methodName, out IServiceMethodInvoker? invoker)
        => _invokers.TryGetValue(BuildKey(serviceName, methodName), out invoker);

    private static string BuildKey(string serviceName, string methodName) => $"{serviceName}.{methodName}";
}
