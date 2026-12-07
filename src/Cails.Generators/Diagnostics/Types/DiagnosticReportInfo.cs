using Cails.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Cails.Generators.Diagnostics.Types;

internal sealed class DiagnosticReportInfo : IEquatable<DiagnosticReportInfo>
{
    public DiagnosticReportInfo(
        string id,
        string filePath,
        TextSpan span,
        LinePositionSpan lineSpan,
        EquatableArray<string> messageArgs,
        DiagnosticSeverity? effectiveSeverity = null)
    {
        Id = id;
        FilePath = filePath;
        Span = span;
        LineSpan = lineSpan;
        MessageArgs = messageArgs;
        EffectiveSeverity = effectiveSeverity ?? CailsDiagnosticDescriptors.Resolve(id).DefaultSeverity;
    }

    public string Id { get; }
    public string FilePath { get; }
    public TextSpan Span { get; }
    public LinePositionSpan LineSpan { get; }
    public EquatableArray<string> MessageArgs { get; }
    public DiagnosticSeverity EffectiveSeverity { get; }

    public static void TryAdd(
        List<DiagnosticReportInfo> diagnostics,
        Compilation? compilation,
        string id,
        Location? location,
        string[] args,
        CancellationToken ct = default)
    {
        var descriptor = CailsDiagnosticDescriptors.Resolve(id);
        var severity = descriptor.DefaultSeverity;

        if (compilation is not null
            && compilation.Options.SpecificDiagnosticOptions.TryGetValue(id, out var configured))
        {
            switch (configured)
            {
                case ReportDiagnostic.Suppress: return;
                case ReportDiagnostic.Error: severity = DiagnosticSeverity.Error; break;
                case ReportDiagnostic.Warn: severity = DiagnosticSeverity.Warning; break;
                case ReportDiagnostic.Info: severity = DiagnosticSeverity.Info; break;
                case ReportDiagnostic.Hidden: severity = DiagnosticSeverity.Hidden; break;
            }
        }

        if (severity != DiagnosticSeverity.Error && IsSuppressedByPragma(location, id, ct))
        {
            return;
        }

        diagnostics.Add(FromLocation(id, location, severity, args));
    }

    public static DiagnosticReportInfo FromLocation(string id, Location? location, params string[] args)
        => FromLocation(id, location, CailsDiagnosticDescriptors.Resolve(id).DefaultSeverity, args);

    public static DiagnosticReportInfo FromLocation(string id, Location? location, DiagnosticSeverity severity, params string[] args)
    {
        if (location is null || !location.IsInSource)
        {
            return new DiagnosticReportInfo(id, string.Empty, default, default, new EquatableArray<string>(args), severity);
        }

        var lineSpan = location.GetLineSpan();
        return new DiagnosticReportInfo(id, lineSpan.Path ?? string.Empty, location.SourceSpan, lineSpan.Span, new EquatableArray<string>(args), severity);
    }

    public Diagnostic ToDiagnostic()
    {
        var descriptor = CailsDiagnosticDescriptors.Resolve(Id);
        var loc = string.IsNullOrEmpty(FilePath)
            ? Location.None
            : Location.Create(FilePath, Span, LineSpan);

        var objArgs = new object[MessageArgs.Length];
        for (var i = 0; i < MessageArgs.Length; i++) { objArgs[i] = MessageArgs[i]; }
        return Diagnostic.Create(descriptor, loc, EffectiveSeverity, additionalLocations: null, properties: null, objArgs);
    }

    public bool Equals(DiagnosticReportInfo? other)
        => other is not null
            && string.Equals(Id, other.Id, StringComparison.Ordinal)
            && string.Equals(FilePath, other.FilePath, StringComparison.Ordinal)
            && Span.Equals(other.Span)
            && LineSpan.Equals(other.LineSpan)
            && EffectiveSeverity == other.EffectiveSeverity
            && MessageArgs.Equals(other.MessageArgs);

    public override bool Equals(object? obj) => obj is DiagnosticReportInfo other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(Id, FilePath, Span.GetHashCode(), LineSpan.GetHashCode(), (int)EffectiveSeverity, MessageArgs.GetHashCode());

    private static bool IsSuppressedByPragma(Location? location, string id, CancellationToken ct)
    {
        if (location?.SourceTree is not { } tree) { return false; }
        var targetPos = location.SourceSpan.Start;
        if (tree.GetRoot(ct) is not CSharpSyntaxNode root || !root.ContainsDirectives) { return false; }
        var suppressed = false;
        for (var directive = root.GetFirstDirective(); directive is not null && directive.SpanStart <= targetPos; directive = directive.GetNextDirective())
        {
            if (directive is not PragmaWarningDirectiveTriviaSyntax pragma) { continue; }
            if (!PragmaMatchesId(pragma, id)) { continue; }
            suppressed = pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword);
        }

        return suppressed;
    }

    private static bool PragmaMatchesId(PragmaWarningDirectiveTriviaSyntax pragma, string id)
    {
        if (pragma.ErrorCodes.Count == 0) { return true; }
        foreach (var code in pragma.ErrorCodes)
        {
            if (string.Equals(code.ToString().Trim(), id, StringComparison.OrdinalIgnoreCase)) { return true; }
        }

        return false;
    }
}
