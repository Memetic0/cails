namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// Thread-safe registry mapping canonical gRPC paths (<c>/Service/Method</c>) to AOT-safe <see cref="IServiceMethodInvoker"/> entries.
/// </summary>
public interface IServiceInvokerRegistry
{
    /// <summary>Registers a service method invoker.</summary>
    /// <param name="invoker">The invoker to register.</param>
    void Register(IServiceMethodInvoker invoker);

    /// <summary>Looks up a registered invoker by service and method name.</summary>
    bool TryGet(string serviceName, string methodName, out IServiceMethodInvoker? invoker);

    /// <summary>Looks up a registered invoker by canonical gRPC path (<c>/Service/Method</c>).</summary>
    bool TryGetByPath(string grpcPath, out IServiceMethodInvoker? invoker);
}
