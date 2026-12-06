using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux GTK file/message dialog service scaffold (full GtkFileChooserNative integration completed in Phase 5).
/// </summary>
public sealed class LinuxDialogService : IDialogService
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> OpenFileAsync(OpenFileDialogOptions options, IWindowHandle? owner = null, CancellationToken ct = default)
        => ValueTask.FromResult<IReadOnlyList<string>>([]);

    /// <inheritdoc />
    public ValueTask<string?> SaveFileAsync(SaveFileDialogOptions options, IWindowHandle? owner = null, CancellationToken ct = default)
        => ValueTask.FromResult<string?>(null);

    /// <inheritdoc />
    public ValueTask<bool> ShowMessageAsync(MessageDialogOptions options, IWindowHandle? owner = null, CancellationToken ct = default)
        => ValueTask.FromResult(false);
}
