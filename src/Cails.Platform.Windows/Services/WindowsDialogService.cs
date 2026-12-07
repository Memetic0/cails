using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Windows.Dialogs;
using Cails.Platform.Windows.Dispatching;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Windowing;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows COM <c>IFileOpenDialog</c>/<c>IFileSaveDialog</c> and <c>MessageBoxW</c> dialog service.
/// </summary>
public sealed class WindowsDialogService : IDialogService
{
    private readonly WindowsUiDispatcher? _dispatcher;

    /// <summary>Initializes a new instance of the <see cref="WindowsDialogService"/> class.</summary>
    public WindowsDialogService()
        : this(null)
    {
    }

    internal WindowsDialogService(WindowsUiDispatcher? dispatcher)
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
        var hwnd = owner is WindowsWindowHandle w ? w.NativeHandle : 0;
        if (!OperatingSystem.IsWindows())
        {
            _ = WindowsDialogSpecMapper.ToOpenDialogFlags(options);
            _ = WindowsDialogSpecMapper.ToFilterSpecs(options.Filters);
            return ValueTask.FromResult<IReadOnlyList<string>>([]);
        }

        return _dispatcher is not null
            ? _dispatcher.InvokeAsync(() => Win32ComFileDialog.ShowOpen(options, hwnd), ct)
            : ValueTask.FromResult(Win32ComFileDialog.ShowOpen(options, hwnd));
    }

    /// <inheritdoc />
    public ValueTask<string?> SaveFileAsync(
        SaveFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        var hwnd = owner is WindowsWindowHandle w ? w.NativeHandle : 0;
        if (!OperatingSystem.IsWindows())
        {
            _ = WindowsDialogSpecMapper.ToSaveDialogFlags(options);
            _ = WindowsDialogSpecMapper.ToFilterSpecs(options.Filters);
            return ValueTask.FromResult<string?>(null);
        }

        return _dispatcher is not null
            ? _dispatcher.InvokeAsync(() => Win32ComFileDialog.ShowSave(options, hwnd), ct)
            : ValueTask.FromResult(Win32ComFileDialog.ShowSave(options, hwnd));
    }

    /// <inheritdoc />
    public ValueTask<bool> ShowMessageAsync(
        MessageDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        var flags = WindowsDialogSpecMapper.ToMessageBoxFlags(options);
        if (!OperatingSystem.IsWindows())
        {
            return ValueTask.FromResult(false);
        }

        var hwnd = owner is WindowsWindowHandle w ? w.NativeHandle : 0;
        return _dispatcher is not null
            ? _dispatcher.InvokeAsync(() => Win32DialogInterop.MessageBoxW(hwnd, options.Message, options.Title, flags) is Win32DialogInterop.IdOk or Win32DialogInterop.IdYes, ct)
            : ValueTask.FromResult(Win32DialogInterop.MessageBoxW(hwnd, options.Message, options.Title, flags) is Win32DialogInterop.IdOk or Win32DialogInterop.IdYes);
    }
}
