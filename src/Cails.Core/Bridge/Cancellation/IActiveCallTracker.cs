namespace Cails.Core.Bridge.Cancellation;

/// <summary>
/// Tracks in-flight RPC calls and streams per call ID and window ID for deterministic cancellation.
/// </summary>
public interface IActiveCallTracker
{
    /// <summary>Gets the current count of active in-flight calls and streams.</summary>
    int ActiveCount { get; }

    /// <summary>Begins tracking a new call or stream owned by <paramref name="windowId"/>.</summary>
    /// <param name="callId">Correlation ID.</param>
    /// <param name="windowId">Owning window ID.</param>
    /// <param name="hostToken">Optional host-wide cancellation token.</param>
    ActiveCallRegistration Track(string callId, string windowId, CancellationToken hostToken = default);

    /// <summary>Attempts to cancel a tracked in-flight call scoped to <paramref name="windowId"/> and <paramref name="callId"/>.</summary>
    /// <param name="windowId">Owning window ID.</param>
    /// <param name="callId">Correlation ID to cancel.</param>
    bool TryCancel(string windowId, string callId);

    /// <summary>Cancels all tracked calls and streams owned by <paramref name="windowId"/>.</summary>
    /// <param name="windowId">Closed window ID.</param>
    int CancelWindowCalls(string windowId);
}
