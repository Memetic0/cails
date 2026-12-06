using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;
using Cails.Platform.Linux.Windowing;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux GTK 3 native <c>GtkMenuBar</c>, <c>GtkMenu</c>, and <c>GtkAccelGroup</c> menu service.
/// </summary>
public sealed class LinuxMenuService : IMenuService
{
    private readonly LinuxUiDispatcher? _dispatcher;
    private readonly Func<IEnumerable<LinuxWindowHandle>>? _windowsProvider;
    private readonly LinuxGtkMenuBuilder _builder = new();
    private readonly Dictionary<string, MenuItemDefinition> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _enabled = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _checked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<nint>> _nativeItems = new(StringComparer.Ordinal);

    /// <summary>Initializes a new standalone <see cref="LinuxMenuService"/>.</summary>
    public LinuxMenuService() { }

    internal LinuxMenuService(LinuxUiDispatcher dispatcher, Func<IEnumerable<LinuxWindowHandle>> windowsProvider)
    {
        _dispatcher = dispatcher;
        _windowsProvider = windowsProvider;
    }

    /// <summary>Gets the most recently configured application menu.</summary>
    public MenuDefinition? CurrentApplicationMenu { get; private set; }

    /// <summary>Gets the number of native GTK menu items currently materialized.</summary>
    public int NativeItemCount => _nativeItems.Values.Sum(static list => list.Count);

    /// <inheritdoc />
    public void SetApplicationMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        CurrentApplicationMenu = menu;
        _builder.ReleaseCallbacks();
        _items.Clear();
        _enabled.Clear();
        _checked.Clear();
        _nativeItems.Clear();
        IndexItems(menu.Items);

        if (_dispatcher?.IsRunning == true && _windowsProvider is not null)
        {
            RunOnUiThread(() =>
            {
                foreach (var win in _windowsProvider())
                {
                    AttachToWindowInternal(win);
                }
            });
        }
    }

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
        IndexItems(menu.Items);

        if (_dispatcher?.IsRunning == true && window is LinuxWindowHandle lw && lw.NativeHandle != 0)
        {
            RunOnUiThread(() =>
            {
                var accelGroup = LinuxDesktopInterop.GetWindowAccelGroup(lw.NativeHandle);
                var popup = LinuxDesktopInterop.NewPopupMenu();
                _builder.PopulateShell(popup, accelGroup, menu.Items, _enabled, _checked, _nativeItems);
                LinuxDesktopInterop.PopupMenu(popup);
            });
        }
    }

    /// <inheritdoc />
    public void SetItemEnabled(string itemId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        _enabled[itemId] = enabled;
        if (_dispatcher?.IsRunning == true && _nativeItems.TryGetValue(itemId, out var handles))
        {
            var copy = handles.ToArray();
            RunOnUiThread(() =>
            {
                foreach (var handle in copy) { LinuxDesktopInterop.SetMenuItemEnabled(handle, enabled ? 1 : 0); }
            });
        }
    }

    /// <inheritdoc />
    public void SetItemChecked(string itemId, bool isChecked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        _checked[itemId] = isChecked;
        if (_dispatcher?.IsRunning == true && _nativeItems.TryGetValue(itemId, out var handles))
        {
            var copy = handles.ToArray();
            RunOnUiThread(() =>
            {
                foreach (var handle in copy) { LinuxDesktopInterop.SetMenuItemChecked(handle, isChecked ? 1 : 0); }
            });
        }
    }

    /// <inheritdoc />
    public bool TryInvokeItem(string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        if (!_items.TryGetValue(itemId, out var item) || (_enabled.TryGetValue(itemId, out var en) && !en))
        {
            return false;
        }

        if (_dispatcher?.IsRunning == true && _nativeItems.TryGetValue(itemId, out var handles) && handles.Count > 0)
        {
            var target = handles[0];
            var activated = false;
            RunOnUiThread(() => activated = LinuxDesktopInterop.ActivateMenuItem(target) != 0);
            return activated;
        }

        item.OnClick?.Invoke();
        return true;
    }

    internal void AttachToWindow(LinuxWindowHandle window)
    {
        if (CurrentApplicationMenu is not null && _dispatcher?.IsRunning == true)
        {
            RunOnUiThread(() => AttachToWindowInternal(window));
        }
    }

    private void AttachToWindowInternal(LinuxWindowHandle window)
    {
        if (CurrentApplicationMenu is null || window.NativeHandle == 0) { return; }
        var accelGroup = LinuxDesktopInterop.GetWindowAccelGroup(window.NativeHandle);
        var menuBar = LinuxDesktopInterop.NewMenuBar();
        _builder.PopulateShell(menuBar, accelGroup, CurrentApplicationMenu.Items, _enabled, _checked, _nativeItems);
        LinuxDesktopInterop.AttachMenuBar(window.NativeHandle, menuBar);
    }

    private void IndexItems(IReadOnlyList<MenuItemDefinition> items)
    {
        foreach (var item in items)
        {
            _items[item.Id] = item;
            _enabled[item.Id] = item.Enabled;
            _checked[item.Id] = item.Checked;
            if (item.Submenu is { Count: > 0 }) { IndexItems(item.Submenu); }
        }
    }

    private void RunOnUiThread(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess()) { action(); return; }
        _dispatcher.InvokeAsync(action).AsTask().GetAwaiter().GetResult();
    }
}
