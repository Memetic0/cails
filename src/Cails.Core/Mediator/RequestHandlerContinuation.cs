namespace Cails.Core.Mediator;

/// <summary>
/// Continuation delegate invoking the next <see cref="IPipelineBehavior{TRequest, TResponse}"/> or terminal request handler.
/// </summary>
public delegate ValueTask<TResponse> RequestHandlerContinuation<TResponse>(CancellationToken ct);
