using Cails.Core.Mediator.Types;

namespace Cails.Core.Mediator;

/// <summary>
/// Handles a single <typeparamref name="TRequest"/> command or query and produces <typeparamref name="TResponse"/>.
/// </summary>
public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>Handles the incoming request asynchronously.</summary>
    ValueTask<TResponse> HandleAsync(TRequest request, CancellationToken ct = default);
}
