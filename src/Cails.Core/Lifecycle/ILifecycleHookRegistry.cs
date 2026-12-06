namespace Cails.Core.Lifecycle;

/// <summary>
/// Registers and executes ordered asynchronous lifecycle hooks for startup, ready, and shutdown phases.
/// </summary>
public interface ILifecycleHookRegistry
{
    /// <summary>
    /// Registers an asynchronous startup hook.
    /// </summary>
    /// <param name="hook">Hook delegate invoked prior to starting the platform event loop.</param>
    void AddStartup(Func<CancellationToken, ValueTask> hook);

    /// <summary>
    /// Registers an asynchronous ready hook.
    /// </summary>
    /// <param name="hook">Hook delegate invoked when the platform event loop signals readiness.</param>
    void AddReady(Func<CancellationToken, ValueTask> hook);

    /// <summary>
    /// Registers an asynchronous shutdown hook.
    /// </summary>
    /// <param name="hook">Hook delegate invoked during graceful shutdown before DI disposal.</param>
    void AddShutdown(Func<CancellationToken, ValueTask> hook);

    /// <summary>
    /// Executes all registered startup hooks in registration order.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    ValueTask RunStartupAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes all registered ready hooks in registration order.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    ValueTask RunReadyAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes all registered shutdown hooks in registration order.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    ValueTask RunShutdownAsync(CancellationToken ct = default);
}
