using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Mock.Dispatching;

namespace Cails.Platform.Mock.Tray;

/// <summary>
/// Headless in-memory implementation of <see cref="ITrayService"/>.
/// </summary>
public sealed class MockTrayService : ITrayService
{
    private readonly MockUiDispatcher _dispatcher;
    private int _activeCount;

    internal MockTrayService(MockUiDispatcher dispatcher) => _dispatcher = dispatcher;

    /// <inheritdoc />
    public bool HasActiveIcon => Volatile.Read(ref _activeCount) > 0;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _dispatcher.VerifyAccess();
        Interlocked.Increment(ref _activeCount);
        return new MockTrayHandle(_dispatcher, options, () => Interlocked.Decrement(ref _activeCount));
    }
}
