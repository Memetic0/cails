using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Mock.Dispatching;

namespace Cails.Platform.Mock.Menus;

/// <summary>
/// Headless in-memory implementation of <see cref="IMenuService"/> supporting dynamic item state and invocation.
/// </summary>
public sealed class MockMenuService : IMenuService
{
    private readonly MockUiDispatcher _dispatcher;
    private readonly Dictionary<string, (MenuItemDefinition Def, bool Enabled, bool Checked)> _items = new(StringComparer.Ordinal);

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
        _items.Clear();
        IndexItems(menu.Items);
    }

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
        _dispatcher.VerifyAccess();
        LastContextMenu = menu;
        IndexItems(menu.Items);
    }

    /// <inheritdoc />
    public void SetItemEnabled(string itemId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        _dispatcher.VerifyAccess();
        if (_items.TryGetValue(itemId, out var entry))
        {
            _items[itemId] = (entry.Def, enabled, entry.Checked);
        }
    }

    /// <inheritdoc />
    public void SetItemChecked(string itemId, bool isChecked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        _dispatcher.VerifyAccess();
        if (_items.TryGetValue(itemId, out var entry))
        {
            _items[itemId] = (entry.Def, entry.Enabled, isChecked);
        }
    }

    /// <inheritdoc />
    public bool TryInvokeItem(string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        _dispatcher.VerifyAccess();
        if (!_items.TryGetValue(itemId, out var entry) || !entry.Enabled)
        {
            return false;
        }

        if (entry.Def.Kind == MenuItemKind.Checkbox)
        {
            _items[itemId] = (entry.Def, entry.Enabled, !entry.Checked);
        }

        entry.Def.OnClick?.Invoke();
        return true;
    }

    /// <summary>Returns whether <paramref name="itemId"/> is currently enabled.</summary>
    public bool IsItemEnabled(string itemId) => _items.TryGetValue(itemId, out var e) && e.Enabled;

    /// <summary>Returns whether <paramref name="itemId"/> is currently checked.</summary>
    public bool IsItemChecked(string itemId) => _items.TryGetValue(itemId, out var e) && e.Checked;

    private void IndexItems(IReadOnlyList<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            _items[item.Id] = (item, item.Enabled, item.Checked);
            if (item.Submenu is not null)
            {
                IndexItems(item.Submenu);
            }
        }
    }
}
