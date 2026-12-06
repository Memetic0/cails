using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Cails.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cails.Generators.Analysis;

internal static class CompilationApiFingerprinter
{
    private static readonly ConditionalWeakTable<SyntaxTree, string> TreeStamps = new();
    private static readonly ConditionalWeakTable<Compilation, string> CompilationStamps = new();
    private static readonly ConcurrentDictionary<string, ServiceModel> ServiceCache = new(StringComparer.Ordinal);

    public static ServiceModel GetOrExtractService(Compilation compilation, INamedTypeSymbol serviceSymbol, CancellationToken ct)
    {
        var compStamp = GetCompilationStamp(compilation, ct);
        var key = compStamp + "|" + serviceSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        if (ServiceCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var extracted = ServiceExtractor.Extract(serviceSymbol, ct);
        if (ServiceCache.Count > 2048)
        {
            ServiceCache.Clear();
        }

        ServiceCache[key] = extracted;
        return extracted;
    }

    private static string GetCompilationStamp(Compilation compilation, CancellationToken ct)
    {
        if (CompilationStamps.TryGetValue(compilation, out var existing))
        {
            return existing;
        }

        var sb = new StringBuilder(1024);
        sb.Append(compilation.AssemblyName ?? string.Empty).Append('\n');
        foreach (var tree in compilation.SyntaxTrees)
        {
            ct.ThrowIfCancellationRequested();
            sb.Append(GetTreeStamp(tree, ct)).Append('\n');
        }

        var stamp = HashString(sb.ToString());
        try { CompilationStamps.Add(compilation, stamp); } catch (ArgumentException) { }
        return stamp;
    }

    private static string GetTreeStamp(SyntaxTree tree, CancellationToken ct)
    {
        if (TreeStamps.TryGetValue(tree, out var existing))
        {
            return existing;
        }

        var root = tree.GetRoot(ct);
        var sb = new StringBuilder(512);
        sb.Append(tree.FilePath ?? string.Empty).Append('|');
        AppendNonBodyTokens(root, sb);
        var stamp = HashString(sb.ToString());
        try { TreeStamps.Add(tree, stamp); } catch (ArgumentException) { }
        return stamp;
    }

    private static void AppendNonBodyTokens(SyntaxNode node, StringBuilder sb)
    {
        foreach (var child in node.ChildNodesAndTokens())
        {
            if (child.IsToken)
            {
                var token = child.AsToken();
                if (token.HasStructuredTrivia)
                {
                    foreach (var trivia in token.LeadingTrivia)
                    {
                        if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                        {
                            sb.Append(trivia.ToFullString());
                        }
                    }
                }

                sb.Append(token.Text).Append(' ');
                continue;
            }

            var childNode = child.AsNode();
            if (childNode is null) { continue; }

            if (childNode is BlockSyntax or ArrowExpressionClauseSyntax && node is MethodDeclarationSyntax)
            {
                // Preserve CAILS003 blocking-call detection while ignoring non-signature method body edits.
                var hasBlocking = false;
                foreach (var tk in childNode.DescendantTokens())
                {
                    if (tk.Text is "Sleep" or "Wait" or "Result" or "GetResult")
                    {
                        hasBlocking = true;
                        break;
                    }
                }

                sb.Append(hasBlocking ? "{B}" : "{}");
                continue;
            }

            AppendNonBodyTokens(childNode, sb);
        }
    }

    private static string HashString(string input)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
        var sb = new StringBuilder(32);
        for (var i = 0; i < 16; i++)
        {
            sb.Append(bytes[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }
}
