using System.Text;
using Cails.Generators.Emission;
using Cails.Sdk.Bindings;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cails.Cli.Bindings;

/// <summary>
/// Fast in-process Roslyn binding generator scanning a backend C# project and synchronizing
/// deterministic TypeScript and <c>.proto</c> bindings to disk in well under 1 second.
/// </summary>
public static class RoslynProjectBindingsGenerator
{
    private const string ImplicitGlobalUsings = """
        global using global::System;
        global using global::System.Collections.Generic;
        global using global::System.IO;
        global using global::System.Linq;
        global using global::System.Net.Http;
        global using global::System.Threading;
        global using global::System.Threading.Tasks;
        """;

    private static readonly CSharpParseOptions ParseOptions = CSharpParseOptions.Default
        .WithLanguageVersion(LanguageVersion.Preview)
        .WithDocumentationMode(DocumentationMode.Parse);

    /// <summary>
    /// Compiles syntax trees under <paramref name="csprojPath"/> in memory, runs <see cref="TypeScriptBundleBuilder"/>,
    /// and atomically writes all binding files into <paramref name="bindingsOutputDirectory"/>.
    /// </summary>
    public static int Generate(
        string csprojPath,
        string bindingsOutputDirectory,
        string? builtOutputDirectory = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(csprojPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingsOutputDirectory);

        var fullCsproj = Path.GetFullPath(csprojPath);
        if (!File.Exists(fullCsproj))
        {
            throw new FileNotFoundException($"Backend project file not found: '{fullCsproj}'.", fullCsproj);
        }

        var projectDir = Path.GetDirectoryName(fullCsproj) ?? throw new InvalidOperationException("Invalid project directory.");
        var assemblyName = Path.GetFileNameWithoutExtension(fullCsproj);
        var syntaxTrees = new List<SyntaxTree>(ParseProjectSources(projectDir, ct))
        {
            CSharpSyntaxTree.ParseText(ImplicitGlobalUsings, ParseOptions, path: "__CailsImplicitUsings.g.cs", cancellationToken: ct),
        };
        var references = ProjectReferenceResolver.Resolve(fullCsproj, builtOutputDirectory);

        var compilation = CSharpCompilation.Create(
            assemblyName,
            syntaxTrees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var generated = TypeScriptBundleBuilder.GenerateFromCompilation(compilation, ct);
        var map = new Dictionary<string, string>(generated.Count, StringComparer.Ordinal);
        foreach (var file in generated)
        {
            map[file.RelativePath] = file.Content;
        }

        return TypeScriptAtomicWriter.WriteAll(Path.GetFullPath(bindingsOutputDirectory), map, pruneOrphans: true);
    }

    /// <summary>Parses all non-generated <c>*.cs</c> files beneath <paramref name="projectDir"/>.</summary>
    public static IReadOnlyList<SyntaxTree> ParseProjectSources(string projectDir, CancellationToken ct = default)
    {
        var nestedProjectDirs = FindNestedProjectDirectories(projectDir);
        var trees = new List<SyntaxTree>();
        foreach (var file in Directory.EnumerateFiles(projectDir, "*.cs", SearchOption.AllDirectories)
                     .OrderBy(static p => p, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            if (IsIgnoredSourceFile(projectDir, file, nestedProjectDirs))
            {
                continue;
            }

            var source = File.ReadAllText(file);
            trees.Add(CSharpSyntaxTree.ParseText(source, ParseOptions, path: file, encoding: Encoding.UTF8, cancellationToken: ct));
        }

        return trees;
    }

    internal static List<SyntaxTree> ParseProjectSourcesWithImplicitUsings(string projectDir, CancellationToken ct = default)
    {
        var trees = new List<SyntaxTree>(ParseProjectSources(projectDir, ct));
        if (trees.Count > 0)
        {
            trees.Add(CSharpSyntaxTree.ParseText(ImplicitGlobalUsings, ParseOptions, path: Path.Combine(projectDir, "__CailsImplicitUsings.g.cs"), cancellationToken: ct));
        }

        return trees;
    }

    private static List<string> FindNestedProjectDirectories(string projectDir)
    {
        var fullRoot = Path.GetFullPath(projectDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var nested = new List<string>();
        foreach (var csproj in Directory.EnumerateFiles(fullRoot, "*.csproj", SearchOption.AllDirectories))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(csproj))?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.IsNullOrEmpty(dir) && !string.Equals(dir, fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                nested.Add(dir + Path.DirectorySeparatorChar);
            }
        }

        return nested;
    }

    private static bool IsIgnoredSourceFile(string projectDir, string fullPath, List<string> nestedProjectDirs)
    {
        if (fullPath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var normalizedFull = Path.GetFullPath(fullPath);
        foreach (var nestedPrefix in nestedProjectDirs)
        {
            if (normalizedFull.StartsWith(nestedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        var rel = Path.GetRelativePath(projectDir, fullPath);
        var segments = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var seg in segments)
        {
            if (string.Equals(seg, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "obj", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "artifacts", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, "node_modules", StringComparison.OrdinalIgnoreCase)
                || string.Equals(seg, ".git", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
