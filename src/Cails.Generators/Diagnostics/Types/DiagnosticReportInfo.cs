using Cails.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Cails.Generators.Diagnostics.Types;

internal sealed class DiagnosticReportInfo : IEquatable<DiagnosticReportInfo>
{
    public DiagnosticReportInfo(
        string id,
        string filePath,
        TextSpan span,
        LinePositionSpan lineSpan,
        EquatableArray<string> messageArgs)
    {
        Id = id;
        FilePath = filePath;
        Span = span;
        LineSpan = lineSpan;
        MessageArgs = messageArgs;
    }

    public string Id { get; }
    public string FilePath { get; }
    public TextSpan Span { get; }
    public LinePositionSpan LineSpan { get; }
    public EquatableArray<string> MessageArgs { get; }

    public static DiagnosticReportInfo FromLocation(string id, Location? location, params string[] args)
    {
        if (location is null || !location.IsInSource)
        {
            return new DiagnosticReportInfo(
                id,
                string.Empty,
                default,
                default,
                new EquatableArray<string>(args));
        }

        var lineSpan = location.GetLineSpan();
        return new DiagnosticReportInfo(
            id,
            lineSpan.Path ?? string.Empty,
            location.SourceSpan,
            lineSpan.Span,
            new EquatableArray<string>(args));
    }

    public Diagnostic ToDiagnostic()
    {
        var descriptor = CailsDiagnosticDescriptors.Resolve(Id);
        var loc = string.IsNullOrEmpty(FilePath)
            ? Location.None
            : Location.Create(FilePath, Span, LineSpan);

        var objArgs = new object[MessageArgs.Length];
        for (var i = 0; i < MessageArgs.Length; i++)
        {
            objArgs[i] = MessageArgs[i];
        }

        return Diagnostic.Create(descriptor, loc, objArgs);
    }

    public bool Equals(DiagnosticReportInfo? other)
        => other is not null
            && string.Equals(Id, other.Id, StringComparison.Ordinal)
            && string.Equals(FilePath, other.FilePath, StringComparison.Ordinal)
            && Span.Equals(other.Span)
            && LineSpan.Equals(other.LineSpan)
            && MessageArgs.Equals(other.MessageArgs);

    public override bool Equals(object? obj) => obj is DiagnosticReportInfo other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(Id, FilePath, Span.GetHashCode(), LineSpan.GetHashCode(), MessageArgs.GetHashCode());
}
