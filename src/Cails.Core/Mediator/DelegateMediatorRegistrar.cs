namespace Cails.Core.Mediator;

/// <summary>
/// Delegate-backed <see cref="IMediatorRegistrar"/> for programmatic registration.
/// </summary>
public sealed class DelegateMediatorRegistrar(Action<IMediatorRegistry> register) : IMediatorRegistrar
{
    private readonly Action<IMediatorRegistry> _register = register ?? throw new ArgumentNullException(nameof(register));

    /// <inheritdoc />
    public void Register(IMediatorRegistry registry) => _register(registry);
}
