namespace Cails.Platform.Abstractions.Dispatching;

/// <summary>
/// Marshals execution onto the OS main UI thread required by native windowing and WebView toolkits.
/// </summary>
public interface IUiDispatcher
{
    /// <summary>
    /// Gets the managed thread identifier of the UI thread associated with this dispatcher.
    /// </summary>
    int UiThreadId { get; }

    /// <summary>
    /// Returns <see langword="true"/> when the current thread is the UI thread.
    /// </summary>
    bool CheckAccess();

    /// <summary>
    /// Throws an <see cref="InvalidOperationException"/> if the caller is not executing on the UI thread.
    /// </summary>
    void VerifyAccess();

    /// <summary>
    /// Enqueues a fire-and-forget work item onto the UI thread.
    /// </summary>
    /// <param name="action">The delegate to execute on the UI thread.</param>
    void Post(Action action);

    /// <summary>
    /// Invokes a synchronous delegate on the UI thread and awaits its completion.
    /// </summary>
    /// <param name="action">The delegate to execute on the UI thread.</param>
    /// <param name="ct">A cancellation token observed prior to execution.</param>
    ValueTask InvokeAsync(Action action, CancellationToken ct = default);

    /// <summary>
    /// Invokes a function on the UI thread and returns its result asynchronously.
    /// </summary>
    /// <typeparam name="T">The return type of the function.</typeparam>
    /// <param name="func">The function to execute on the UI thread.</param>
    /// <param name="ct">A cancellation token observed prior to execution.</param>
    ValueTask<T> InvokeAsync<T>(Func<T> func, CancellationToken ct = default);

    /// <summary>
    /// Invokes an asynchronous delegate starting on the UI thread and awaits its completion.
    /// </summary>
    /// <param name="asyncAction">The asynchronous delegate to execute.</param>
    /// <param name="ct">A cancellation token passed to the delegate and observed prior to execution.</param>
    ValueTask InvokeAsync(Func<CancellationToken, ValueTask> asyncAction, CancellationToken ct = default);
}
