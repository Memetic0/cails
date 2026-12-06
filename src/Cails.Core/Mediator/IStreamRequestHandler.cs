using Cails.Core.Mediator.Types;

namespace Cails.Core.Mediator;

/// <summary>
/// Handles a streaming <typeparamref name="TRequest"/> and yields an <see cref="IAsyncEnumerable{T}"/> of <typeparamref name="TItem"/>.
/// </summary>
public interface IStreamRequestHandler<in TRequest, out TItem>
    where TRequest : IStreamRequest<TItem>
{
    /// <summary>Handles the incoming streaming request.</summary>
    IAsyncEnumerable<TItem> HandleStreamAsync(TRequest request, CancellationToken ct = default);
}
