namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// Per-call execution context passed to invoked Cails service methods.
/// </summary>
public sealed class CallContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CallContext"/> class.
    /// </summary>
    /// <param name="callId">Correlation identifier assigned by the frontend runtime.</param>
    /// <param name="windowId">Identifier of the window that initiated the call.</param>
    /// <param name="origin">Verified trusted origin URI of the caller.</param>
    /// <param name="requestServices">Scoped dependency injection service provider for this invocation.</param>
    /// <param name="cancellationToken">Cancellation token triggered on JS <c>AbortSignal</c> or window close.</param>
    public CallContext(
        string callId,
        string windowId,
        Uri origin,
        IServiceProvider requestServices,
        CancellationToken cancellationToken)
    {
        CallId = callId ?? throw new ArgumentNullException(nameof(callId));
        WindowId = windowId ?? throw new ArgumentNullException(nameof(windowId));
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        RequestServices = requestServices ?? throw new ArgumentNullException(nameof(requestServices));
        CancellationToken = cancellationToken;
    }

    /// <summary>Gets the correlation identifier of this call.</summary>
    public string CallId { get; }

    /// <summary>Gets the originating window identifier.</summary>
    public string WindowId { get; }

    /// <summary>Gets the verified origin URI of the caller.</summary>
    public Uri Origin { get; }

    /// <summary>Gets the per-call scoped <see cref="IServiceProvider"/>.</summary>
    public IServiceProvider RequestServices { get; }

    /// <summary>Gets the cancellation token tied to the JS <c>AbortSignal</c> and window lifetime.</summary>
    public CancellationToken CancellationToken { get; }
}
