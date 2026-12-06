using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Mock.Dispatching;

namespace Cails.Platform.Mock.Menus;

/// <summary>
/// Headless in-memory implementation of <see cref="IMenuService"/>.
/// </summary>
public sealed class MockMenuService : IMenuService
{
    private readonly MockUiDispatcher _dispatcher;

    internal MockMenuService(MockUiDispatcher dispatcher) => _dispatcher = dispatcher;

    /// <summary>Gets the last menu applied via <see cref="SetApplicationMenu"/>.</summary>
    public MenuDefinition? ApplicationMenu { get; private set; }

    /// <summary>Gets the last context menu shown via <see cref="ShowContextMenu"/>.</summary>
    public MenuDefinition? LastContextMenu { get; private set; }

    /// <inheritdoc />
    public void SetApplicationMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        _dispatcher.VerifyAccess();
        ApplicationMenu = menu;
    }

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
        _dispatcher.VerifyAccess();
        LastContextMenu = menu;
    }
}
