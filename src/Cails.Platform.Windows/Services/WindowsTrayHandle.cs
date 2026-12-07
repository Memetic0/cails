using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Interop.Types;
using Cails.Platform.Windows.Tray;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Active Windows <c>Shell_NotifyIconW</c> tray icon handle with deterministic zero-residue cleanup.
/// </summary>
public sealed class WindowsTrayHandle : ITrayHandle
{
    private readonly uint _iconId;
    private readonly nint _sinkHwnd;
    private readonly Action<WindowsTrayHandle> _onDisposed;
    private nint _hIcon;
    private int _disposed;

    internal WindowsTrayHandle(uint iconId, nint sinkHwnd, TrayOptions options, Action<WindowsTrayHandle> onDisposed)
    {
        ArgumentNullException.ThrowIfNull(options);
        _iconId = iconId;
        _sinkHwnd = sinkHwnd;
        _onDisposed = onDisposed;
        Tooltip = options.Tooltip;
        IconPng = options.IconPng.ToArray();
        ApplyNative(ShellNotifyIconInterop.NimAdd, options.IconPng.Span);
    }

    internal uint IconId => _iconId;

    /// <inheritdoc />
    public string Tooltip { get; private set; }

    /// <summary>Gets the latest PNG icon payload assigned to this tray handle.</summary>
    public ReadOnlyMemory<byte> IconPng { get; private set; }

    /// <summary>Gets the latest context menu attached to this tray handle.</summary>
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
        ApplyNative(ShellNotifyIconInterop.NimModify, ReadOnlySpan<byte>.Empty);
    }

    /// <inheritdoc />
    public void SetIcon(ReadOnlyMemory<byte> iconPng)
    {
        IconPng = iconPng.ToArray();
        ApplyNative(ShellNotifyIconInterop.NimModify, iconPng.Span);
    }

    /// <inheritdoc />
    public void SetMenu(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        CurrentMenu = menu;
    }

    internal void RaiseClicked() => Clicked?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    public unsafe void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) { return; }

        if (OperatingSystem.IsWindows())
        {
            var data = new Win32NotifyIconData
            {
                CbSize = (uint)Marshal.SizeOf<Win32NotifyIconData>(),
                HWnd = _sinkHwnd,
                UId = _iconId,
            };
            ShellNotifyIconInterop.Shell_NotifyIconW(ShellNotifyIconInterop.NimDelete, &data);
            if (_hIcon != 0)
            {
                ShellNotifyIconInterop.DestroyIcon(_hIcon);
                _hIcon = 0;
            }
        }

        _onDisposed(this);
    }

    private unsafe void ApplyNative(uint message, ReadOnlySpan<byte> newPng)
    {
        if (!OperatingSystem.IsWindows()) { return; }

        if (WindowsPngIconBuilder.IsValidPng(newPng))
        {
            var size = WindowsPngIconBuilder.GetScaledTrayIconPixels(96);
            fixed (byte* ptr = newPng)
            {
                var nextIcon = ShellNotifyIconInterop.CreateIconFromResourceEx(ptr, (uint)newPng.Length, 1, 0x00030000, size, size, 0);
                if (nextIcon != 0)
                {
                    if (_hIcon != 0) { ShellNotifyIconInterop.DestroyIcon(_hIcon); }
                    _hIcon = nextIcon;
                }
            }
        }

        var flags = ShellNotifyIconInterop.NifTip
            | (_hIcon != 0 ? ShellNotifyIconInterop.NifIcon : 0u)
            | (_sinkHwnd != 0 ? ShellNotifyIconInterop.NifMessage : 0u);
        var data = new Win32NotifyIconData
        {
            CbSize = (uint)Marshal.SizeOf<Win32NotifyIconData>(),
            HWnd = _sinkHwnd,
            UId = _iconId,
            UFlags = flags,
            UCallbackMessage = User32Interop.WmCailsTray,
            HIcon = _hIcon,
        };

        var tipLen = Math.Min(Tooltip.Length, 127);
        for (var i = 0; i < tipLen; i++) { data.SzTip[i] = Tooltip[i]; }
        data.SzTip[tipLen] = '\0';
        ShellNotifyIconInterop.Shell_NotifyIconW(message, &data);
    }
}
