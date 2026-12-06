namespace Cails.Core.Tests.Fixtures;

internal sealed class SingletonDisposableTracker : IAsyncDisposable
{
    public Guid InstanceId { get; } = Guid.NewGuid();

    public bool DisposedAsync { get; private set; }

    public ValueTask DisposeAsync()
    {
        DisposedAsync = true;
        return ValueTask.CompletedTask;
    }
}
