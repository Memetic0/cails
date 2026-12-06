using Cails.Core.Mediator.Types;

namespace Cails.Core.Mediator;

/// <summary>
/// Middleware behavior wrapping execution of <see cref="IRequestHandler{TRequest, TResponse}"/>
/// in registration order (logging, validation, telemetry, authorization).
/// </summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>Intercepts request execution and optionally invokes <paramref name="continuation"/>.</summary>
    ValueTask<TResponse> HandleAsync(
        TRequest request,
        RequestHandlerContinuation<TResponse> continuation,
        CancellationToken ct = default);
}
