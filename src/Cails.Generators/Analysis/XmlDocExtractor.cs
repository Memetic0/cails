using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class XmlDocExtractor
{
    private static readonly char[] WhitespaceSeparators = { ' ', '\t', '\r', '\n' };
    public static string? ExtractSummary(ISymbol symbol)
    {
        if (!MayHaveDocumentation(symbol))
        {
            return null;
        }

        var xml = symbol.GetDocumentationCommentXml();
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            var doc = XDocument.Parse("<root>" + xml + "</root>");
            var summary = doc.Descendants("summary").FirstOrDefault();
            return summary is null ? null : NormalizeWhitespace(summary.Value);
        }
        catch
        {
            return null;
        }
    }

    public static Dictionary<string, string> ExtractParamDocs(ISymbol symbol)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!MayHaveDocumentation(symbol))
        {
            return result;
        }

        var xml = symbol.GetDocumentationCommentXml();
        if (string.IsNullOrWhiteSpace(xml))
        {
            return result;
        }

        try
        {
            var doc = XDocument.Parse("<root>" + xml + "</root>");
            foreach (var paramEl in doc.Descendants("param"))
            {
                var name = paramEl.Attribute("name")?.Value;
                var text = NormalizeWhitespace(paramEl.Value);
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(text))
                {
                    result[name!] = text!;
                }
            }
        }
        catch
        {
            // Ignore malformed XML doc comments gracefully.
        }

        return result;
    }

    public static void AppendJsDoc(StringBuilder sb, string indent, string? summary, IReadOnlyList<(string Name, string Doc)>? paramDocs = null)
    {
        var hasSummary = !string.IsNullOrWhiteSpace(summary);
        var hasParams = paramDocs is not null && paramDocs.Count > 0;
        if (!hasSummary && !hasParams)
        {
            return;
        }

        if (hasSummary && !hasParams)
        {
            sb.Append(indent).Append("/** ").Append(EscapeJsDoc(summary!)).Append(" */\n");
            return;
        }

        sb.Append(indent).Append("/**\n");
        if (hasSummary)
        {
            sb.Append(indent).Append(" * ").Append(EscapeJsDoc(summary!)).Append('\n');
        }

        if (paramDocs is not null)
        {
            foreach (var (name, doc) in paramDocs)
            {
                sb.Append(indent).Append(" * @param ").Append(name).Append(' ').Append(EscapeJsDoc(doc)).Append('\n');
            }
        }

        sb.Append(indent).Append(" */\n");
    }

    private static bool MayHaveDocumentation(ISymbol symbol)
    {
        var syntaxRefs = symbol.DeclaringSyntaxReferences;
        if (syntaxRefs.IsEmpty)
        {
            return true;
        }

        for (var i = 0; i < syntaxRefs.Length; i++)
        {
            if (syntaxRefs[i].GetSyntax().HasStructuredTrivia)
            {
                return true;
            }
        }

        return false;
    }

    private static string EscapeJsDoc(string text) => text.Replace("*/", "*\\/");

    private static string? NormalizeWhitespace(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var parts = raw.Split(WhitespaceSeparators, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? null : string.Join(" ", parts);
    }
}
