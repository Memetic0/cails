using System.Text.Json;
using Cails.Core.Hosting;
using Cails.Generators.Incremental;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cails.Generators.Tests.Helpers;

internal static class RoslynTestHost
{
    private static readonly Lazy<MetadataReference[]> CoreReferences = new(BuildCoreReferences);

    public static CSharpCompilation CreateCompilation(
        string source,
        string assemblyName = "TestApp",
        IEnumerable<MetadataReference>? extraReferences = null)
        => CreateCompilation([source], assemblyName, extraReferences);

    public static CSharpCompilation CreateCompilation(
        IEnumerable<string> sources,
        string assemblyName = "TestApp",
        IEnumerable<MetadataReference>? extraReferences = null)
    {
        var parseOptions = CSharpParseOptions.Default
            .WithLanguageVersion(LanguageVersion.Preview)
            .WithDocumentationMode(DocumentationMode.Parse);
        var trees = sources.Select((s, i) => CSharpSyntaxTree.ParseText(s, parseOptions, path: $"File{i}.cs")).ToArray();

        var refs = extraReferences is null
            ? CoreReferences.Value
            : CoreReferences.Value.Concat(extraReferences).ToArray();

        return CSharpCompilation.Create(
            assemblyName,
            trees,
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    public static GeneratorDriverRunResult RunGenerator(CSharpCompilation compilation, bool trackSteps = false)
    {
        var generator = new CailsIncrementalGenerator().AsSourceGenerator();
        var options = new GeneratorDriverOptions(
            disabledOutputs: IncrementalGeneratorOutputKind.None,
            trackIncrementalGeneratorSteps: trackSteps);

        GeneratorDriver driver = CSharpGeneratorDriver.Create([generator], driverOptions: options);
        driver = driver.RunGenerators(compilation);
        return driver.GetRunResult();
    }

    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Cails.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Unable to locate Cails.sln");
    }

    private static MetadataReference[] BuildCoreReferences()
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System.Private.CoreLib",
            "System.Runtime",
            "System.Collections",
            "System.Collections.Immutable",
            "System.Linq",
            "System.Threading",
            "System.Threading.Tasks",
            "System.Text.Json",
            "System.Memory",
            "System.ObjectModel",
            "netstandard",
            "mscorlib",
        };

        var trustedPaths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))?.Split(Path.PathSeparator) ?? [];
        var refs = new List<MetadataReference>(allowed.Count + 2);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in trustedPaths)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) { continue; }
            var name = Path.GetFileNameWithoutExtension(path);
            if (allowed.Contains(name) && seen.Add(path))
            {
                refs.Add(MetadataReference.CreateFromFile(path));
            }
        }

        foreach (var t in new[] { typeof(CailsApp), typeof(JsonSerializer) })
        {
            var loc = t.Assembly.Location;
            if (!string.IsNullOrWhiteSpace(loc) && seen.Add(loc))
            {
                refs.Add(MetadataReference.CreateFromFile(loc));
            }
        }

        return refs.ToArray();
    }
}
