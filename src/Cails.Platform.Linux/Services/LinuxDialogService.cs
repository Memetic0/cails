using System.Text;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;
using Cails.Platform.Linux.Windowing;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux GTK 3 / XDG Desktop Portal native file and message dialog service.
/// </summary>
public sealed class LinuxDialogService : IDialogService
{
    private readonly LinuxUiDispatcher? _dispatcher;

    /// <summary>Initializes a new standalone <see cref="LinuxDialogService"/>.</summary>
    public LinuxDialogService() { }

    internal LinuxDialogService(LinuxUiDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> OpenFileAsync(
        OpenFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        if (_dispatcher is null || !_dispatcher.IsRunning)
        {
            return [];
        }

        var ownerPeer = owner is LinuxWindowHandle lw ? lw.NativeHandle : 0;
        var action = options.SelectDirectories ? 1 : 0;
        var (names, patterns) = FormatFilters(options.Filters);
        var joined = await _dispatcher.InvokeAsync(() => RunFileChooserCore(
            ownerPeer, options.Title ?? "Open", action, options.AllowMultiple,
            options.DefaultDirectory, null, names, patterns), ct).ConfigureAwait(false);

        return string.IsNullOrEmpty(joined)
            ? []
            : joined.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <inheritdoc />
    public async ValueTask<string?> SaveFileAsync(
        SaveFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        if (_dispatcher is null || !_dispatcher.IsRunning)
        {
            return null;
        }

        var ownerPeer = owner is LinuxWindowHandle lw ? lw.NativeHandle : 0;
        var (names, patterns) = FormatFilters(options.Filters);
        var joined = await _dispatcher.InvokeAsync(() => RunFileChooserCore(
            ownerPeer, options.Title ?? "Save", 2, false,
            options.DefaultDirectory, options.DefaultFileName, names, patterns), ct).ConfigureAwait(false);

        return string.IsNullOrEmpty(joined) ? null : joined;
    }

    /// <inheritdoc />
    public async ValueTask<bool> ShowMessageAsync(
        MessageDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ct.ThrowIfCancellationRequested();
        if (_dispatcher is null || !_dispatcher.IsRunning)
        {
            return false;
        }

        var ownerPeer = owner is LinuxWindowHandle lw ? lw.NativeHandle : 0;
        return await _dispatcher.InvokeAsync(() =>
        {
            var dlg = LinuxDesktopInterop.CreateMessageDialog(
                ownerPeer, options.Title, options.Message, (int)options.Kind, (int)options.Buttons);
            return LinuxDesktopInterop.RunMessageDialog(dlg) != 0;
        }, ct).ConfigureAwait(false);
    }

    internal static int InspectFileChooserFilterCount(OpenFileDialogOptions options, LinuxWindowHandle? owner = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var ownerPeer = owner?.NativeHandle ?? 0;
        var (names, patterns) = FormatFilters(options.Filters);
        var chooser = LinuxDesktopInterop.CreateFileChooser(
            ownerPeer, options.Title ?? "Open", options.SelectDirectories ? 1 : 0,
            options.AllowMultiple ? 1 : 0, options.DefaultDirectory, null, names, patterns);
        try
        {
            return chooser == 0 ? 0 : LinuxDesktopInterop.GetFileChooserFilterCount(chooser);
        }
        finally
        {
            if (chooser != 0) { LinuxDesktopInterop.DestroyFileChooser(chooser); }
        }
    }

    internal static bool CreateAndDismissMessageDialogForTest(
        MessageDialogOptions options,
        int gtkResponseId,
        LinuxWindowHandle? owner = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var dlg = LinuxDesktopInterop.CreateMessageDialog(
            owner?.NativeHandle ?? 0, options.Title, options.Message, (int)options.Kind, (int)options.Buttons);
        return dlg != 0 && LinuxDesktopInterop.DismissMessageDialogForTest(dlg, gtkResponseId) != 0;
    }

    internal static (string? Names, string? Patterns) FormatFilters(IReadOnlyList<FileDialogFilter>? filters)
    {
        if (filters is null || filters.Count == 0) { return (null, null); }
        var names = new List<string>(filters.Count);
        var patterns = new List<string>(filters.Count);
        foreach (var filter in filters)
        {
            names.Add(filter.DisplayName);
            var globs = filter.Extensions.Select(static ext =>
                ext.Contains('*', StringComparison.Ordinal) ? ext : "*." + ext.TrimStart('.'));
            patterns.Add(string.Join(';', globs));
        }

        return (string.Join('\n', names), string.Join('\n', patterns));
    }

    private static unsafe string? RunFileChooserCore(
        nint ownerPeer,
        string title,
        int action,
        bool selectMultiple,
        string? defaultDir,
        string? defaultName,
        string? filterNames,
        string? filterPatterns)
    {
        var chooser = LinuxDesktopInterop.CreateFileChooser(
            ownerPeer, title, action, selectMultiple ? 1 : 0, defaultDir, defaultName, filterNames, filterPatterns);
        if (chooser == 0) { return null; }

        try
        {
            var len = LinuxDesktopInterop.RunFileChooserAlloc(chooser, out var outPtr);
            if (len <= 0 || outPtr is null) { return null; }
            try
            {
                return Encoding.UTF8.GetString(new ReadOnlySpan<byte>(outPtr, len));
            }
            finally
            {
                LinuxDesktopInterop.NativeFree(outPtr);
            }
        }
        finally
        {
            LinuxDesktopInterop.DestroyFileChooser(chooser);
        }
    }
}
