using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// Active macOS <c>NSStatusItem</c> menu bar icon handle with template image support and clean removal on dispose.
/// </summary>
public sealed class MacOSTrayHandle : ITrayHandle
{
    private readonly Action<MacOSTrayHandle> _onDisposed;
    private readonly MacOSUiDispatcher? _dispatcher;
    private GCHandle _selfHandle;
    private nint _nativeHandle;
    private int _disposed;

    internal MacOSTrayHandle(TrayOptions options, Action<MacOSTrayHandle> onDisposed, MacOSUiDispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _onDisposed = onDisposed;
        _dispatcher = dispatcher;
        Tooltip = options.Tooltip;
        IsTemplateImage = options.IsTemplateImage;
        IconPng = options.IconPng.ToArray();
        CreateNative(options.Tooltip, options.IconPng.Span, options.IsTemplateImage);
    }

    /// <inheritdoc />
    public string Tooltip { get; private set; }

    /// <summary>Gets a value indicating whether the icon is rendered as an auto-tinting macOS template image.</summary>
    public bool IsTemplateImage { get; }

    /// <summary>Gets the latest PNG icon payload assigned to this status item.</summary>
    public ReadOnlyMemory<byte> IconPng { get; private set; }

    /// <summary>Gets the latest context menu attached to this status item.</summary>
    public MenuDefinition? CurrentMenu { get; private set; }

    /// <summary>Gets a value indicating whether this handle has been disposed.</summary>
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <inheritdoc />
    public event EventHandler? Clicked;

    /// <inheritdoc />
    public void SetTooltip(string tooltip)
    {
        ArgumentNullException.ThrowIfNull(tooltip);
        Tooltip = tooltip;
        RunOnUiThread(() => { if (_nativeHandle != 0 && OperatingSystem.IsMacOS()) { MacOSDesktopInterop.StatusItemSetTooltip(_nativeHandle, tooltip); } });
    }

    /// <inheritdoc />
    public unsafe void SetIcon(ReadOnlyMemory<byte> iconPng)
    {
        IconPng = iconPng.ToArray();
        RunOnUiThread(() =>
        {
            if (_nativeHandle != 0 && OperatingSystem.IsMacOS() && !IconPng.IsEmpty)
            {
                fixed (byte* ptr = IconPng.Span)
                {
                    MacOSDesktopInterop.StatusItemSetIcon(_nativeHandle, ptr, IconPng.Length, IsTemplateImage ? 1 : 0);
                }
            }
        });
    }

    /// <inheritdoc />
    public void SetMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        CurrentMenu = menu;
    }

    internal void RaiseClicked() => Clicked?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        RunOnUiThread(() =>
        {
            if (_nativeHandle != 0 && OperatingSystem.IsMacOS())
            {
                MacOSDesktopInterop.StatusItemDestroy(_nativeHandle);
                _nativeHandle = 0;
            }
        });

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }

        _onDisposed(this);
    }

    private unsafe void CreateNative(string tooltip, ReadOnlySpan<byte> png, bool isTemplate)
    {
        if (!OperatingSystem.IsMacOS()) { return; }
        _selfHandle = GCHandle.Alloc(this);
        fixed (byte* ptr = png)
        {
            _nativeHandle = MacOSDesktopInterop.StatusItemCreate(
                tooltip, ptr, png.Length, isTemplate ? 1 : 0, &OnStatusItemClicked, GCHandle.ToIntPtr(_selfHandle));
        }

        if (_nativeHandle == 0 && _selfHandle.IsAllocated)
        {
            _selfHandle.Free();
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

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnStatusItemClicked(nint userData)
    {
        try
        {
            if (GCHandle.FromIntPtr(userData).Target is MacOSTrayHandle handle) { handle.RaiseClicked(); }
        }
        catch { /* Never unwind managed exceptions across AppKit NSStatusItem callbacks. */ }
    }
}
