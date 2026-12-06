namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// Thread-safe registry mapping <c>(service, method)</c> pairs to AOT-safe <see cref="IServiceMethodInvoker"/> entries.
/// </summary>
public interface IServiceInvokerRegistry
{
    /// <summary>Registers a service method invoker.</summary>
    /// <param name="invoker">The invoker to register.</param>
    void Register(IServiceMethodInvoker invoker);

    /// <summary>Looks up a registered invoker by service and method name.</summary>
    /// <param name="serviceName">Target service name.</param>
    /// <param name="methodName">Target method name.</param>
    /// <param name="invoker">Resolved invoker if registered.</param>
    bool TryGet(string serviceName, string methodName, out IServiceMethodInvoker? invoker);
}
