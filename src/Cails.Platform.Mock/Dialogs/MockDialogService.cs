using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Mock.Dispatching;

namespace Cails.Platform.Mock.Dialogs;

/// <summary>
/// Headless in-memory implementation of <see cref="IDialogService"/> with programmable test responses.
/// </summary>
public sealed class MockDialogService : IDialogService
{
    private readonly MockUiDispatcher _dispatcher;

    internal MockDialogService(MockUiDispatcher dispatcher) => _dispatcher = dispatcher;

    /// <summary>Gets or sets the next result returned by <see cref="OpenFileAsync"/>.</summary>
    public IReadOnlyList<string> NextOpenFileResult { get; set; } = [];

    /// <summary>Gets or sets the next result returned by <see cref="SaveFileAsync"/>.</summary>
    public string? NextSaveFileResult { get; set; }

    /// <summary>Gets or sets the next result returned by <see cref="ShowMessageAsync"/>.</summary>
    public bool NextMessageResult { get; set; } = true;

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> OpenFileAsync(
        OpenFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
        => _dispatcher.InvokeAsync(() => NextOpenFileResult, ct);

    /// <inheritdoc />
    public ValueTask<string?> SaveFileAsync(
        SaveFileDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
        => _dispatcher.InvokeAsync(() => NextSaveFileResult, ct);

    /// <inheritdoc />
    public ValueTask<bool> ShowMessageAsync(
        MessageDialogOptions options,
        IWindowHandle? owner = null,
        CancellationToken ct = default)
        => _dispatcher.InvokeAsync(() => NextMessageResult, ct);
}
