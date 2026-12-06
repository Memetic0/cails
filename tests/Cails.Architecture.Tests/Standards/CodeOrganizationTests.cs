using Cails.Architecture.Tests.Helpers;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Cails.Architecture.Tests.Standards;

public sealed class CodeOrganizationTests
{
    private const int MaxLinesPerSourceFile = 180;

    private static IEnumerable<(string ProjectName, string FilePath, string RelativePath)> EnumerateSrcFiles()
    {
        var srcRoot = Path.Combine(RepositoryLocator.FindRoot(), "src");
        foreach (var projectDir in Directory.EnumerateDirectories(srcRoot))
        {
            var projectName = Path.GetFileName(projectDir);
            foreach (var file in Directory.EnumerateFiles(projectDir, "*.cs", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(projectDir, file);
                if (rel.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                    || rel.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                yield return (projectName, file, rel);
            }
        }
    }

    [Fact]
    public void EverySrcFileHasAtMostOnePrimaryTypeMatchingFilename()
    {
        foreach (var (projectName, filePath, relPath) in EnumerateSrcFiles())
        {
            if (string.Equals(Path.GetFileName(filePath), "Program.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath)).GetCompilationUnitRoot();
            var types = root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().ToList();
            var delegates = root.DescendantNodes().OfType<DelegateDeclarationSyntax>().ToList();
            var total = types.Count + delegates.Count;

            Assert.True(
                total == 1,
                $"File '{projectName}/{relPath}' declares {total} types; expected exactly 1 type per file.");

            var declaredName = types.Count == 1 ? types[0].Identifier.Text : delegates[0].Identifier.Text;
            var expectedName = Path.GetFileNameWithoutExtension(filePath);
            Assert.Equal(expectedName, declaredName);
        }
    }

    [Fact]
    public void EverySrcFileRespectsMaximumLineCountBudget()
    {
        foreach (var (projectName, filePath, relPath) in EnumerateSrcFiles())
        {
            var lineCount = File.ReadLines(filePath).Count();
            Assert.True(
                lineCount <= MaxLinesPerSourceFile,
                $"File '{projectName}/{relPath}' has {lineCount} lines (max allowed: {MaxLinesPerSourceFile}).");
        }
    }

    [Fact]
    public void EverySrcFileUsesFileScopedNamespaceMatchingFolderHierarchy()
    {
        foreach (var (projectName, filePath, relPath) in EnumerateSrcFiles())
        {
            if (string.Equals(Path.GetFileName(filePath), "Program.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath)).GetCompilationUnitRoot();
            var fileScoped = root.Members.OfType<FileScopedNamespaceDeclarationSyntax>().SingleOrDefault();
            Assert.NotNull(fileScoped);

            var dirPart = Path.GetDirectoryName(relPath);
            var expectedNamespace = string.IsNullOrEmpty(dirPart)
                ? projectName
                : $"{projectName}.{dirPart.Replace(Path.DirectorySeparatorChar, '.').Replace(Path.AltDirectorySeparatorChar, '.')}";

            Assert.Equal(expectedNamespace, fileScoped.Name.ToString());
        }
    }

    [Fact]
    public void EnumsEventArgsAndOptionsResideInDedicatedTypesSubfolders()
    {
        var typeSuffixes = new[] { "EventArgs", "Options", "Bounds", "Info", "Payload", "Definition", "Filter", "Request", "Response" };

        foreach (var (projectName, filePath, relPath) in EnumerateSrcFiles())
        {
            if (string.Equals(Path.GetFileName(filePath), "Program.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath)).GetCompilationUnitRoot();
            var ns = root.Members.OfType<FileScopedNamespaceDeclarationSyntax>().Single().Name.ToString();
            var typeDecl = root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().SingleOrDefault();
            if (typeDecl is null)
            {
                continue;
            }

            var typeName = typeDecl.Identifier.Text;

            var mustBeInTypes = typeDecl is EnumDeclarationSyntax
                || typeSuffixes.Any(s => typeName.EndsWith(s, StringComparison.Ordinal));

            if (mustBeInTypes)
            {
                Assert.True(
                    ns.EndsWith(".Types", StringComparison.Ordinal),
                    $"Type '{typeName}' in '{projectName}/{relPath}' should live in a 'Types' subfolder/namespace (found '{ns}').");
            }
        }
    }
}
