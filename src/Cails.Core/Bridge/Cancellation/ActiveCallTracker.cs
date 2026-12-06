using System.Collections.Concurrent;

namespace Cails.Core.Bridge.Cancellation;

/// <summary>
/// Thread-safe <see cref="IActiveCallTracker"/> backed by <see cref="ConcurrentDictionary{TKey, TValue}"/>.
/// </summary>
public sealed class ActiveCallTracker : IActiveCallTracker
{
    private readonly ConcurrentDictionary<string, ActiveCallRegistration> _active = new(StringComparer.Ordinal);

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

        var registration = new ActiveCallRegistration(callId, windowId, cts, id => _active.TryRemove(id, out _));
        if (!_active.TryAdd(callId, registration))
        {
            cts.Dispose();
            throw new InvalidOperationException($"Duplicate active call identifier '{callId}'.");
        }

        return registration;
    }

    /// <inheritdoc />
    public bool TryCancel(string callId)
    {
        if (_active.TryGetValue(callId, out var entry))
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
        foreach (var (_, entry) in _active)
        {
            if (string.Equals(entry.WindowId, windowId, StringComparison.Ordinal))
            {
                entry.Cancel();
                cancelled++;
            }
        }

        return cancelled;
    }
}
