using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Mock.Dispatching;

namespace Cails.Platform.Mock.Tray;

/// <summary>
/// Headless in-memory implementation of <see cref="ITrayHandle"/>.
/// </summary>
public sealed class MockTrayHandle : ITrayHandle
{
    private readonly MockUiDispatcher _dispatcher;
    private readonly Action _onDisposed;
    private int _disposed;

    internal MockTrayHandle(MockUiDispatcher dispatcher, TrayOptions options, Action onDisposed)
    {
        _dispatcher = dispatcher;
        Tooltip = options.Tooltip;
        _onDisposed = onDisposed;
    }

    /// <inheritdoc />
    public string Tooltip { get; private set; }

    /// <inheritdoc />
    public event EventHandler? Clicked;

    /// <inheritdoc />
    public void SetTooltip(string tooltip)
    {
        _dispatcher.VerifyAccess();
        Tooltip = tooltip;
    }

    /// <inheritdoc />
    public void SetIcon(ReadOnlyMemory<byte> iconPng) => _dispatcher.VerifyAccess();

    /// <inheritdoc />
    public void SetMenu(MenuDefinition menu) => _dispatcher.VerifyAccess();

    /// <summary>Simulates a user click on the tray icon.</summary>
    public void SimulateClick() => Clicked?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _onDisposed();
        }
    }
}
