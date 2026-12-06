namespace Cails.Core.Tests.Fixtures;

internal sealed class ScopedInstanceTracker
{
    public Guid InstanceId { get; } = Guid.NewGuid();
}
