using System.Text;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.MacOS.Dialogs;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS AppKit <c>NSOpenPanel</c>, <c>NSSavePanel</c>, and <c>NSAlert</c> dialog service.
/// </summary>
public sealed class MacOSDialogService : IDialogService
{
    private const int ResultBufferBytes = 65536;

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> OpenFileAsync(
        OpenFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        var csv = MacOSDialogFilterMapper.ToExtensionsCsv(options.Filters);
        if (!OperatingSystem.IsMacOS())
        {
            return ValueTask.FromResult<IReadOnlyList<string>>([]);
        }

        var joined = RunOpenNative(options, csv);
        IReadOnlyList<string> paths = string.IsNullOrEmpty(joined)
            ? []
            : joined.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return ValueTask.FromResult(paths);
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
        if (!OperatingSystem.IsMacOS())
        {
            return ValueTask.FromResult<string?>(null);
        }

        return ValueTask.FromResult(RunSaveNative(options, csv));
    }

    /// <inheritdoc />
    public ValueTask<bool> ShowMessageAsync(
        MessageDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsMacOS())
        {
            return ValueTask.FromResult(false);
        }

        var res = MacOSDesktopInterop.DialogMessage(0, options.Title, options.Message, (int)options.Kind, (int)options.Buttons);
        return ValueTask.FromResult(res != 0);
    }

    private static unsafe string? RunOpenNative(OpenFileDialogOptions options, string? csv)
    {
        var buf = new byte[ResultBufferBytes];
        fixed (byte* ptr = buf)
        {
            var len = MacOSDesktopInterop.DialogOpen(
                0, options.Title, options.DefaultDirectory,
                options.AllowMultiple ? 1 : 0, options.SelectDirectories ? 1 : 0,
                csv, ptr, buf.Length);
            return len > 0 ? Encoding.UTF8.GetString(buf, 0, Math.Min(len, buf.Length - 1)) : null;
        }
    }

    private static unsafe string? RunSaveNative(SaveFileDialogOptions options, string? csv)
    {
        var buf = new byte[ResultBufferBytes];
        fixed (byte* ptr = buf)
        {
            var len = MacOSDesktopInterop.DialogSave(
                0, options.Title, options.DefaultDirectory, options.DefaultFileName, csv, ptr, buf.Length);
            return len > 0 ? Encoding.UTF8.GetString(buf, 0, Math.Min(len, buf.Length - 1)) : null;
        }
    }
}
