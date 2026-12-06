namespace Cails.Core.Mediator;

/// <summary>
/// Extension hook implemented by generated or user code to register reflection-free Mediator dispatchers and codecs.
/// </summary>
public interface IMediatorRegistrar
{
    /// <summary>Registers handlers and notification codecs with <paramref name="registry"/>.</summary>
    void Register(IMediatorRegistry registry);
}
