namespace Cails.Core.Lifecycle;

internal sealed class LifecycleHookRegistry : ILifecycleHookRegistry
{
    private readonly List<Func<CancellationToken, ValueTask>> _startup = [];
    private readonly List<Func<CancellationToken, ValueTask>> _ready = [];
    private readonly List<Func<CancellationToken, ValueTask>> _shutdown = [];

    public void AddStartup(Func<CancellationToken, ValueTask> hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        _startup.Add(hook);
    }

    public void AddReady(Func<CancellationToken, ValueTask> hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        _ready.Add(hook);
    }

    public void AddShutdown(Func<CancellationToken, ValueTask> hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        _shutdown.Add(hook);
    }

    public ValueTask RunStartupAsync(CancellationToken ct = default) => RunAllAsync(_startup, ct);

    public ValueTask RunReadyAsync(CancellationToken ct = default) => RunAllAsync(_ready, ct);

    public ValueTask RunShutdownAsync(CancellationToken ct = default) => RunAllAsync(_shutdown, ct);

    private static async ValueTask RunAllAsync(
        List<Func<CancellationToken, ValueTask>> hooks,
        CancellationToken ct)
    {
        foreach (var hook in hooks)
        {
            await hook(ct).ConfigureAwait(false);
        }
    }
}
