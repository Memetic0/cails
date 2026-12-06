namespace Cails.Core.Mediator.Types;

/// <summary>
/// Marker interface for a Mediator command or query returning <typeparamref name="TResponse"/>.
/// </summary>
/// <typeparam name="TResponse">Response type returned by the matching request handler.</typeparam>
public interface IRequest<out TResponse>;
