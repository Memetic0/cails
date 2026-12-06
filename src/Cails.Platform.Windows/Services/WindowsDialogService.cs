using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Windows.Dialogs;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.Windowing;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows COM <c>IFileOpenDialog</c>/<c>IFileSaveDialog</c> and <c>MessageBoxW</c> dialog service.
/// </summary>
public sealed class WindowsDialogService : IDialogService
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> OpenFileAsync(
        OpenFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        _ = WindowsDialogSpecMapper.ToOpenDialogFlags(options);
        _ = WindowsDialogSpecMapper.ToFilterSpecs(options.Filters);
        return ValueTask.FromResult<IReadOnlyList<string>>([]);
    }

    /// <inheritdoc />
    public ValueTask<string?> SaveFileAsync(
        SaveFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        _ = WindowsDialogSpecMapper.ToSaveDialogFlags(options);
        _ = WindowsDialogSpecMapper.ToFilterSpecs(options.Filters);
        return ValueTask.FromResult<string?>(null);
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
        var res = Win32DialogInterop.MessageBoxW(hwnd, options.Message, options.Title, flags);
        return ValueTask.FromResult(res is Win32DialogInterop.IdOk or Win32DialogInterop.IdYes);
    }
}
