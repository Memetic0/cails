using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;
using Cails.Platform.MacOS.Menus;
using Cails.Platform.MacOS.Windowing;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS AppKit <c>NSMenu</c> application and context menu service with responder-chain Edit role wiring.
/// </summary>
public sealed class MacOSMenuService : IMenuService
{
    private readonly MacOSUiDispatcher? _dispatcher;
    private readonly MacOSNativeMenuBuilder _appBuilder = new();
    private readonly MacOSNativeMenuBuilder _popupBuilder = new();
    private readonly Dictionary<string, MenuItemDefinition> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _enabled = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _checked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _selectors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, nint> _nativeItems = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="MacOSMenuService"/> class.</summary>
    public MacOSMenuService()
    {
        MacOSLibraryResolver.EnsureRegistered();
    }

    internal MacOSMenuService(MacOSUiDispatcher dispatcher)
        : this()
    {
        _dispatcher = dispatcher;
    }

    /// <summary>Gets the most recently configured application menu.</summary>
    public MenuDefinition? CurrentApplicationMenu { get; private set; }

    /// <summary>Gets the Objective-C selector bound to a registered item identifier, if any.</summary>
    public string? GetBoundSelector(string itemId) => _selectors.GetValueOrDefault(itemId);

    /// <summary>Returns whether a registered menu item is currently enabled.</summary>
    public bool IsItemEnabled(string itemId) => _enabled.GetValueOrDefault(itemId, false);

    /// <summary>Returns whether a registered menu item is currently checked.</summary>
    public bool IsItemChecked(string itemId) => _checked.GetValueOrDefault(itemId, false);

    /// <inheritdoc />
    public void SetApplicationMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        RunOnUiThread(() =>
        {
            CurrentApplicationMenu = menu;
            _appBuilder.ReleaseAll();
            _items.Clear();
            _enabled.Clear();
            _checked.Clear();
            _selectors.Clear();
            _nativeItems.Clear();
            IndexRecursive(menu.Items);

            if (OperatingSystem.IsMacOS())
            {
                var root = _appBuilder.BuildNativeMenu("MainMenu", menu.Items, _enabled, _checked, _nativeItems, trackForRelease: true);
                MacOSDesktopInterop.MenuSetAppMenu(root);
            }
        });
    }

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
        RunOnUiThread(() =>
        {
            _popupBuilder.ReleaseAll();
            IndexRecursive(menu.Items);

            if (OperatingSystem.IsMacOS())
            {
                var popup = _popupBuilder.BuildNativeMenu("Context", menu.Items, _enabled, _checked, _nativeItems, trackForRelease: false);
                var winHandle = (window as MacOSWindowHandle)?.NativeHandle ?? 0;
                try { MacOSDesktopInterop.MenuPopup(popup, winHandle, x ?? 0, y ?? 0); }
                finally { if (popup != 0) { MacOSDesktopInterop.MenuDestroy(popup); } }
            }
        });
    }

    /// <inheritdoc />
    public void SetItemEnabled(string itemId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        RunOnUiThread(() =>
        {
            _enabled[itemId] = enabled;
            if (OperatingSystem.IsMacOS() && _nativeItems.TryGetValue(itemId, out var ptr) && ptr != 0)
            {
                MacOSDesktopInterop.MenuItemSetEnabled(ptr, enabled ? 1 : 0);
            }
        });
    }

    /// <inheritdoc />
    public void SetItemChecked(string itemId, bool isChecked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        RunOnUiThread(() =>
        {
            _checked[itemId] = isChecked;
            if (OperatingSystem.IsMacOS() && _nativeItems.TryGetValue(itemId, out var ptr) && ptr != 0)
            {
                MacOSDesktopInterop.MenuItemSetChecked(ptr, isChecked ? 1 : 0);
            }
        });
    }

    /// <inheritdoc />
    public bool TryInvokeItem(string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        if (!_items.TryGetValue(itemId, out var item) || (_enabled.TryGetValue(itemId, out var en) && !en))
        {
            return false;
        }

        item.OnClick?.Invoke();
        return true;
    }

    private void IndexRecursive(IReadOnlyList<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            _items[item.Id] = item;
            _enabled[item.Id] = item.Enabled;
            _checked[item.Id] = item.Checked;
            _selectors[item.Id] = MacOSRoleSelectorMapper.ResolveSelector(item.Role);
            if (item.Submenu is { Count: > 0 }) { IndexRecursive(item.Submenu); }
        }
    }

    private void RunOnUiThread(Action action)
    {
        if (_dispatcher is { IsRunning: true } && !_dispatcher.CheckAccess())
        {
            _dispatcher.InvokeAsync(action).AsTask().GetAwaiter().GetResult();
            return;
        }

        action();
    }
}
