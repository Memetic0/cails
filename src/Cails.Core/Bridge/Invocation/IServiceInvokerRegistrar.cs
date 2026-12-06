namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// Extensibility contract implemented by Roslyn-generated or manual service registrars
/// to register <see cref="IServiceMethodInvoker"/> entries into <see cref="IServiceInvokerRegistry"/> via DI.
/// </summary>
public interface IServiceInvokerRegistrar
{
    /// <summary>
    /// Registers one or more service method invokers into <paramref name="registry"/>.
    /// </summary>
    /// <param name="registry">The target invoker registry.</param>
    void Register(IServiceInvokerRegistry registry);
}
