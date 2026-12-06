namespace Cails.Core.Events;

internal sealed class EventSubscriptionHandle : IDisposable
{
    private Action? _unsubscribe;

    public EventSubscriptionHandle(Action unsubscribe) => _unsubscribe = unsubscribe;

    public void Dispose()
    {
        Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
    }
}
