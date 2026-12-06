namespace Cails.Core.Bridge.Cancellation;

/// <summary>
/// Registration token representing an active in-flight RPC call or async stream.
/// </summary>
public sealed class ActiveCallRegistration : IDisposable
{
    private readonly Action<string> _onComplete;
    private readonly CancellationTokenSource _cts;
    private int _disposed;

    internal ActiveCallRegistration(string callId, string windowId, CancellationTokenSource cts, Action<string> onComplete)
    {
        CallId = callId;
        WindowId = windowId;
        _cts = cts;
        _onComplete = onComplete;
    }

    /// <summary>Gets the call correlation identifier.</summary>
    public string CallId { get; }

    /// <summary>Gets the owning window identifier.</summary>
    public string WindowId { get; }

    /// <summary>Gets the cancellation token triggered on client cancel or window closure.</summary>
    public CancellationToken Token => _cts.Token;

    internal void Cancel()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            try { _cts.Cancel(); }
            catch (ObjectDisposedException) { }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _onComplete(CallId);
            _cts.Dispose();
        }
    }
}
