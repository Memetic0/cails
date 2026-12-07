using System.Collections.Concurrent;

namespace Cails.Core.Bridge.Cancellation;

/// <summary>
/// Thread-safe <see cref="IActiveCallTracker"/> backed by <see cref="ConcurrentDictionary{TKey, TValue}"/>.
/// </summary>
public sealed class ActiveCallTracker : IActiveCallTracker
{
    private readonly ConcurrentDictionary<(string WindowId, string CallId), ActiveCallRegistration> _active = new();

    /// <inheritdoc />
    public int ActiveCount => _active.Count;

    /// <inheritdoc />
    public ActiveCallRegistration Track(string callId, string windowId, CancellationToken hostToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(callId);
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);

        var cts = hostToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(hostToken)
            : new CancellationTokenSource();

        var key = (windowId, callId);
        var registration = new ActiveCallRegistration(callId, windowId, cts, () => _active.TryRemove(key, out _));
        if (!_active.TryAdd(key, registration))
        {
            cts.Dispose();
            throw new InvalidOperationException($"Duplicate active call identifier '{callId}' for window '{windowId}'.");
        }

        return registration;
    }

    /// <inheritdoc />
    public bool TryCancel(string windowId, string callId)
    {
        if (string.IsNullOrWhiteSpace(windowId) || string.IsNullOrWhiteSpace(callId))
        {
            return false;
        }

        if (_active.TryGetValue((windowId, callId), out var entry))
        {
            entry.Cancel();
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public int CancelWindowCalls(string windowId)
    {
        var cancelled = 0;
        foreach (var (key, entry) in _active)
        {
            if (string.Equals(key.WindowId, windowId, StringComparison.Ordinal))
            {
                entry.Cancel();
                cancelled++;
            }
        }

        return cancelled;
    }
}
