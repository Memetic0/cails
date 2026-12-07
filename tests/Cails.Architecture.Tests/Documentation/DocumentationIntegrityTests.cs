using System.Text.RegularExpressions;
using Cails.Architecture.Tests.Helpers;
using Cails.Assets.Providers;
using Cails.Core.Hosting;
using Cails.Generators.Incremental;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Mock.Hosting;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Architecture.Tests.Documentation;

public sealed partial class DocumentationIntegrityTests
{
    private static readonly string[] RequiredDocs =
    [
        "README.md",
        "docs/quickstart.md",
        "docs/bridge-and-codegen.md",
        "docs/security-model.md",
        "docs/wails-to-cails-migration.md",
    ];

    [Fact]
    public void AllDocumentationFilesExistAndHaveZeroBrokenRelativeLinksOrAnchors()
    {
        var root = RepositoryLocator.FindRoot();

        foreach (var rel in RequiredDocs)
        {
            var fullPath = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath), $"Missing required documentation file '{rel}'.");
            var content = File.ReadAllText(fullPath);
            Assert.False(string.IsNullOrWhiteSpace(content), $"Documentation file '{rel}' is empty.");

            var stripped = FencedCodeRegex().Replace(content, string.Empty);
            foreach (Match match in MarkdownLinkRegex().Matches(stripped))
            {
                var target = match.Groups["target"].Value.Trim();
                if (string.IsNullOrEmpty(target)
                    || target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var parts = target.Split('#', 2);
                var filePart = parts[0];
                var anchorPart = parts.Length == 2 ? parts[1] : null;

                var targetFile = string.IsNullOrEmpty(filePart)
                    ? fullPath
                    : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(fullPath)!, filePart));

                Assert.True(
                    File.Exists(targetFile) || Directory.Exists(targetFile),
                    $"Broken link '{target}' in '{rel}' (resolved to '{targetFile}').");

                if (!string.IsNullOrEmpty(anchorPart) && File.Exists(targetFile))
                {
                    var headings = ExtractHeadingSlugs(File.ReadAllText(targetFile));
                    Assert.True(
                        headings.Contains(anchorPart),
                        $"Broken anchor '#{anchorPart}' in '{rel}' -> '{Path.GetRelativePath(root, targetFile)}'. Available: [{string.Join(", ", headings)}]");
                }
            }
        }
    }

    [Fact]
    public void AllCSharpCompileCheckSnippetsInDocsCompileCleanlyWithCailsGenerator()
    {
        var root = RepositoryLocator.FindRoot();
        var references = CollectMetadataReferences();
        var totalSnippets = 0;

        foreach (var rel in RequiredDocs)
        {
            var fullPath = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            var content = File.ReadAllText(fullPath);

            var idx = 0;
            foreach (Match match in CompileCheckBlockRegex().Matches(content))
            {
                idx++;
                totalSnippets++;
                var code = match.Groups["code"].Value;

                var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
                var globalUsingsTree = CSharpSyntaxTree.ParseText(
                    """
                    global using System;
                    global using System.Collections.Generic;
                    global using System.IO;
                    global using System.Linq;
                    global using System.Threading;
                    global using System.Threading.Tasks;
                    """,
                    parseOptions);
                var syntaxTree = CSharpSyntaxTree.ParseText(code, parseOptions);
                var compilation = CSharpCompilation.Create(
                    $"DocSnippet_{Path.GetFileNameWithoutExtension(rel)}_{idx}",
                    [globalUsingsTree, syntaxTree],
                    references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

                var driver = CSharpGeneratorDriver.Create([new CailsIncrementalGenerator().AsSourceGenerator()], parseOptions: parseOptions);
                driver.RunGeneratorsAndUpdateCompilation(compilation, out var updatedCompilation, out var generatorDiagnostics);

                var errors = generatorDiagnostics
                    .Concat(updatedCompilation.GetDiagnostics())
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
                    .ToList();

                Assert.True(
                    errors.Count == 0,
                    $"Doc snippet #{idx} in '{rel}' failed compilation:\n{string.Join('\n', errors.Select(e => e.ToString()))}");
            }
        }

        Assert.True(totalSnippets >= 5, $"Expected at least 5 compile-checked C# doc snippets, found {totalSnippets}.");
    }

    private static HashSet<string> ExtractHeadingSlugs(string markdown)
    {
        var stripped = FencedCodeRegex().Replace(markdown, string.Empty);
        var slugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in HeadingRegex().Matches(stripped))
        {
            var raw = m.Groups["text"].Value.Trim().ToLowerInvariant();
            var slug = NonSlugCharRegex().Replace(raw, string.Empty).Replace(' ', '-');
            slugs.Add(slug);
        }

        return slugs;
    }

    private static List<MetadataReference> CollectMetadataReferences()
    {
        var refs = new Dictionary<string, MetadataReference>(StringComparer.OrdinalIgnoreCase);
        var tpa = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty;
        foreach (var path in tpa.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (File.Exists(path))
            {
                refs[Path.GetFileName(path)] = MetadataReference.CreateFromFile(path);
            }
        }

        var extraAssemblies = new[]
        {
            typeof(IPlatformHost).Assembly,
            typeof(IAssetProvider).Assembly,
            typeof(CailsApp).Assembly,
            typeof(MockPlatformHost).Assembly,
            typeof(ServiceCollection).Assembly,
        };

        foreach (var asm in extraAssemblies)
        {
            if (!string.IsNullOrEmpty(asm.Location) && File.Exists(asm.Location))
            {
                refs[Path.GetFileName(asm.Location)] = MetadataReference.CreateFromFile(asm.Location);
            }
        }

        return [.. refs.Values];
    }

    [GeneratedRegex(@"```[\s\S]*?```", RegexOptions.Multiline)]
    private static partial Regex FencedCodeRegex();

    [GeneratedRegex(@"\[[^\]]+\]\((?<target>[^)\s]+)\)", RegexOptions.Multiline)]
    private static partial Regex MarkdownLinkRegex();

    [GeneratedRegex(@"^#{1,6}\s+(?<text>.+?)\s*$", RegexOptions.Multiline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"[^a-z0-9\s-]", RegexOptions.Compiled)]
    private static partial Regex NonSlugCharRegex();

    [GeneratedRegex(@"```csharp\s+compile-check\r?\n(?<code>[\s\S]*?)\r?\n```", RegexOptions.Multiline)]
    private static partial Regex CompileCheckBlockRegex();
}
