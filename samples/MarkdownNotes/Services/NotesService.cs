using System.Collections.Concurrent;
using Cails.Core.Attributes;
using Cails.Core.Mediator;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Dialogs;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using MarkdownNotes.Contracts;

namespace MarkdownNotes.Services;

[CailsService]
public sealed class NotesService
{
    private readonly ConcurrentDictionary<string, NoteDocument> _notes = new(StringComparer.Ordinal);
    private readonly IMediator _mediator;
    private readonly IWindowManager _windows;
    private readonly IDialogService _dialogs;

    public NotesService(IMediator mediator, IWindowManager windows, IDialogService dialogs)
    {
        _mediator = mediator;
        _windows = windows;
        _dialogs = dialogs;

        _notes["welcome"] = new NoteDocument(
            "welcome",
            "Welcome to Cails Notes",
            "# Cails Markdown Notes\n\n- Zero-network binary Protobuf gRPC bridge\n- Multi-window live preview\n- Native dialogs & system tray");
    }

    public ValueTask<NoteListReply> ListNotesAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(new NoteListReply(_notes.Values.OrderBy(n => n.Id, StringComparer.Ordinal).ToArray()));
    }

    public async ValueTask<NoteSaveReply> SaveNoteAsync(string id, string title, string markdown, CancellationToken ct = default)
    {
        var key = string.IsNullOrWhiteSpace(id) ? $"note-{Guid.NewGuid():N}" : id;
        var doc = new NoteDocument(key, title, markdown);
        _notes[key] = doc;

        await _mediator.PublishAsync(new NoteUpdatedNotification(key, title, markdown), ct).ConfigureAwait(false);
        var words = markdown.Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Length;
        return new NoteSaveReply(key, words, _windows.All.Count > 1 ? _windows.All[^1].Id : string.Empty);
    }

    public async ValueTask<string> OpenDetachedPreviewAsync(string noteId, CancellationToken ct = default)
    {
        var title = _notes.TryGetValue(noteId, out var note) ? $"Preview — {note.Title}" : "Markdown Preview";
        var secondary = await _windows.CreateAsync(
            new WindowOptions(title, Width: 720, Height: 560, InitialUri: new Uri($"cails://app/?preview={Uri.EscapeDataString(noteId)}")),
            ct: ct).ConfigureAwait(false);
        return secondary.Id;
    }

    public async ValueTask<string> ExportNoteAsync(string noteId, CancellationToken ct = default)
    {
        if (!_notes.TryGetValue(noteId, out var note))
        {
            return string.Empty;
        }

        var targetPath = await _dialogs.SaveFileAsync(
            new SaveFileDialogOptions("Export Markdown Note", DefaultFileName: $"{note.Id}.md", Filters: [new FileDialogFilter("Markdown", ["*.md"])]),
            ct: ct).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(targetPath))
        {
            await File.WriteAllTextAsync(targetPath, note.Markdown, ct).ConfigureAwait(false);
        }

        return targetPath ?? string.Empty;
    }
}
