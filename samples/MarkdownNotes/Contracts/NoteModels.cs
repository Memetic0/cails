using Cails.Core.Attributes;
using Cails.Core.Mediator.Types;

namespace MarkdownNotes.Contracts;

public sealed record NoteDocument(
    [property: CailsField(1)] string Id,
    [property: CailsField(2)] string Title,
    [property: CailsField(3)] string Markdown);

public sealed record NoteListReply(
    [property: CailsField(1)] IReadOnlyList<NoteDocument> Notes);

public sealed record NoteSaveReply(
    [property: CailsField(1)] string Id,
    [property: CailsField(2)] int WordCount,
    [property: CailsField(3)] string PreviewWindowId);

[CailsEvent("notes.updated")]
public sealed record NoteUpdatedNotification(
    [property: CailsField(1)] string Id,
    [property: CailsField(2)] string Title,
    [property: CailsField(3)] string Markdown) : INotification;
