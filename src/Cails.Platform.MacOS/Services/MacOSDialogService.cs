using System.Text;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.MacOS.Dialogs;
using Cails.Platform.MacOS.Dispatching;
using Cails.Platform.MacOS.Interop;
using Cails.Platform.MacOS.Windowing;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS AppKit <c>NSOpenPanel</c>, <c>NSSavePanel</c>, and <c>NSAlert</c> dialog service.
/// </summary>
public sealed class MacOSDialogService : IDialogService
{
    private const int ResultBufferBytes = 65536;
    private readonly MacOSUiDispatcher? _dispatcher;

    /// <summary>Initializes a new instance of the <see cref="MacOSDialogService"/> class.</summary>
    public MacOSDialogService()
    {
        MacOSLibraryResolver.EnsureRegistered();
    }

    internal MacOSDialogService(MacOSUiDispatcher dispatcher)
        : this()
    {
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> OpenFileAsync(
        OpenFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        var csv = MacOSDialogFilterMapper.ToExtensionsCsv(options.Filters);
        if (!OperatingSystem.IsMacOS()) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }

        var ownerHandle = (owner as MacOSWindowHandle)?.NativeHandle ?? 0;
        return DispatchAsync<IReadOnlyList<string>>(() =>
        {
            var joined = RunOpenNative(ownerHandle, options, csv);
            return string.IsNullOrEmpty(joined) ? [] : joined.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }, ct);
    }

    /// <inheritdoc />
    public ValueTask<string?> SaveFileAsync(
        SaveFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        var csv = MacOSDialogFilterMapper.ToExtensionsCsv(options.Filters);
        if (!OperatingSystem.IsMacOS()) { return ValueTask.FromResult<string?>(null); }

        var ownerHandle = (owner as MacOSWindowHandle)?.NativeHandle ?? 0;
        return DispatchAsync(() => RunSaveNative(ownerHandle, options, csv), ct);
    }

    /// <inheritdoc />
    public ValueTask<bool> ShowMessageAsync(
        MessageDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsMacOS()) { return ValueTask.FromResult(false); }

        var ownerHandle = (owner as MacOSWindowHandle)?.NativeHandle ?? 0;
        return DispatchAsync(
            () => MacOSDesktopInterop.DialogMessage(ownerHandle, options.Title, options.Message, (int)options.Kind, (int)options.Buttons) != 0,
            ct);
    }

    private ValueTask<T> DispatchAsync<T>(Func<T> func, CancellationToken ct)
    {
        if (_dispatcher is { IsRunning: true } && !_dispatcher.CheckAccess())
        {
            return _dispatcher.InvokeAsync(func, ct);
        }

        return ValueTask.FromResult(func());
    }

    private static unsafe string? RunOpenNative(nint ownerHandle, OpenFileDialogOptions options, string? csv)
    {
        var buf = new byte[ResultBufferBytes];
        fixed (byte* ptr = buf)
        {
            var len = MacOSDesktopInterop.DialogOpen(
                ownerHandle, options.Title, options.DefaultDirectory,
                options.AllowMultiple ? 1 : 0, options.SelectDirectories ? 1 : 0,
                csv, ptr, buf.Length);
            return len > 0 ? Encoding.UTF8.GetString(buf, 0, Math.Min(len, buf.Length - 1)) : null;
        }
    }

    private static unsafe string? RunSaveNative(nint ownerHandle, SaveFileDialogOptions options, string? csv)
    {
        var buf = new byte[ResultBufferBytes];
        fixed (byte* ptr = buf)
        {
            var len = MacOSDesktopInterop.DialogSave(
                ownerHandle, options.Title, options.DefaultDirectory, options.DefaultFileName, csv, ptr, buf.Length);
            return len > 0 ? Encoding.UTF8.GetString(buf, 0, Math.Min(len, buf.Length - 1)) : null;
        }
    }
}
