using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Active Linux <c>org.kde.StatusNotifierItem</c> D-Bus system tray handle.
/// </summary>
public sealed class LinuxTrayHandle : ITrayHandle
{
    private readonly LinuxUiDispatcher? _dispatcher;
    private readonly Action<LinuxTrayHandle> _onDisposed;
    private readonly LinuxGtkMenuBuilder _menuBuilder = new();
    private GCHandle _selfHandle;
    private nint _nativeHandle;
    private int _disposed;

    internal LinuxTrayHandle(string id, TrayOptions options, LinuxUiDispatcher? dispatcher, Action<LinuxTrayHandle> onDisposed)
    {
        ArgumentNullException.ThrowIfNull(options);
        _dispatcher = dispatcher;
        _onDisposed = onDisposed;
        Id = id;
        Tooltip = options.Tooltip;
        IconPng = options.IconPng.ToArray();
        CreateNative(id, options.Tooltip);
        if (!options.IconPng.IsEmpty) { ApplyNativeIcon(IconPng); }
    }

    /// <summary>Gets the D-Bus StatusNotifierItem identifier.</summary>
    public string Id { get; }
    /// <inheritdoc />
    public string Tooltip { get; private set; }
    /// <summary>Gets the latest PNG icon payload assigned to this tray handle.</summary>
    public ReadOnlyMemory<byte> IconPng { get; private set; }
    /// <summary>Gets the latest context menu attached to this tray handle.</summary>
    public MenuDefinition? CurrentMenu { get; private set; }
    /// <summary>Gets a value indicating whether the StatusNotifierWatcher D-Bus service accepted registration.</summary>
    public bool IsRegisteredWithWatcher => _nativeHandle != 0 && LinuxDesktopInterop.SniIsRegistered(_nativeHandle) != 0;
    /// <summary>Gets a value indicating whether a live D-Bus SNI object is exported on the session bus.</summary>
    public bool HasNativeObject => _nativeHandle != 0;
    /// <inheritdoc />
    public event EventHandler? Clicked;

    /// <inheritdoc />
    public void SetTooltip(string tooltip)
    {
        ArgumentNullException.ThrowIfNull(tooltip);
        Tooltip = tooltip;
        if (_nativeHandle != 0) { LinuxDesktopInterop.SniSetTooltip(_nativeHandle, tooltip); }
    }

    /// <inheritdoc />
    public void SetIcon(ReadOnlyMemory<byte> iconPng)
    {
        IconPng = iconPng.ToArray();
        ApplyNativeIcon(IconPng);
    }

    /// <inheritdoc />
    public void SetMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        CurrentMenu = menu;
        if (_nativeHandle == 0 || _dispatcher?.IsRunning != true) { return; }

        void Attach()
        {
            if (_nativeHandle == 0) { return; }
            _menuBuilder.ReleaseCallbacks();
            var enabled = new Dictionary<string, bool>(StringComparer.Ordinal);
            var checkedMap = new Dictionary<string, bool>(StringComparer.Ordinal);
            var nativeItems = new Dictionary<string, List<nint>>(StringComparer.Ordinal);
            IndexState(menu.Items, enabled, checkedMap);
            var popup = LinuxDesktopInterop.NewPopupMenu();
            _menuBuilder.PopulateShell(popup, 0, menu.Items, enabled, checkedMap, nativeItems);
            LinuxDesktopInterop.SniSetMenu(_nativeHandle, popup);
        }

        if (_dispatcher.CheckAccess()) { Attach(); }
        else { _dispatcher.InvokeAsync(Attach).AsTask().GetAwaiter().GetResult(); }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) { return; }

        if (_nativeHandle != 0)
        {
            var handle = _nativeHandle;
            _nativeHandle = 0;
            if (_dispatcher?.IsRunning == true && !_dispatcher.CheckAccess())
            {
                _dispatcher.InvokeAsync(() => LinuxDesktopInterop.SniDestroy(handle)).AsTask().GetAwaiter().GetResult();
            }
            else
            {
                LinuxDesktopInterop.SniDestroy(handle);
            }
        }

        _menuBuilder.ReleaseCallbacks();
        if (_selfHandle.IsAllocated) { _selfHandle.Free(); }
        _onDisposed(this);
    }

    private unsafe void ApplyNativeIcon(ReadOnlyMemory<byte> iconPng)
    {
        if (_nativeHandle == 0) { return; }
        if (iconPng.IsEmpty)
        {
            LinuxDesktopInterop.SniSetIcon(_nativeHandle, null, 0);
            return;
        }

        fixed (byte* ptr = iconPng.Span)
        {
            LinuxDesktopInterop.SniSetIcon(_nativeHandle, ptr, iconPng.Length);
        }
    }

    private static void IndexState(IReadOnlyList<MenuItemDefinition> items, Dictionary<string, bool> enabled, Dictionary<string, bool> checkedMap)
    {
        foreach (var item in items)
        {
            enabled[item.Id] = item.Enabled;
            checkedMap[item.Id] = item.Checked;
            if (item.Submenu is { Count: > 0 }) { IndexState(item.Submenu, enabled, checkedMap); }
        }
    }

    private unsafe void CreateNative(string id, string tooltip)
    {
        _selfHandle = GCHandle.Alloc(this);
        _nativeHandle = LinuxDesktopInterop.SniCreate(
            id,
            string.IsNullOrWhiteSpace(tooltip) ? "Cails" : tooltip,
            tooltip,
            &OnTrayClicked,
            GCHandle.ToIntPtr(_selfHandle),
            out _);

        if (_nativeHandle == 0 && _selfHandle.IsAllocated) { _selfHandle.Free(); }
    }

    private void RaiseClicked() => Clicked?.Invoke(this, EventArgs.Empty);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnTrayClicked(nint userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is LinuxTrayHandle handle) { handle.RaiseClicked(); }
        }
        catch { /* Never unwind across native GLib/D-Bus frames. */ }
    }
}
