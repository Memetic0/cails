using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows dialog service scaffold (full IFileOpenDialog/TaskDialogIndirect integration completed in Phase 5).
/// </summary>
public sealed class WindowsDialogService : IDialogService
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
