using System.Text.Json;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cails.Cli.Bindings;

internal static class MsBuildAssetsReferenceLoader
{
    internal static void LoadProjectAndNuGetReferences(
        string csprojPath,
        Dictionary<string, MetadataReference> byFileName,
        Func<string, bool> isManagedAssembly,
        CancellationToken ct = default)
    {
        var fullCsproj = Path.GetFullPath(csprojPath);
        if (!File.Exists(fullCsproj)) { return; }

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { fullCsproj };
        LoadProjectAssetsJson(fullCsproj, byFileName, isManagedAssembly);
        LoadTransitiveProjectReferences(fullCsproj, byFileName, visited, isManagedAssembly, ct);
    }

    private static void LoadTransitiveProjectReferences(
        string csprojPath,
        Dictionary<string, MetadataReference> byFileName,
        HashSet<string> visited,
        Func<string, bool> isManagedAssembly,
        CancellationToken ct)
    {
        var projectDir = Path.GetDirectoryName(csprojPath);
        if (string.IsNullOrWhiteSpace(projectDir)) { return; }

        XDocument doc;
        try { doc = XDocument.Load(csprojPath); }
        catch { return; }

        foreach (var pr in doc.Descendants().Where(static e => e.Name.LocalName == "ProjectReference"))
        {
            ct.ThrowIfCancellationRequested();
            var include = pr.Attribute("Include")?.Value;
            if (string.IsNullOrWhiteSpace(include)) { continue; }

            var outputItemType = pr.Attribute("OutputItemType")?.Value ?? pr.Elements().FirstOrDefault(static e => e.Name.LocalName == "OutputItemType")?.Value;
            var refOutAsm = pr.Attribute("ReferenceOutputAssembly")?.Value ?? pr.Elements().FirstOrDefault(static e => e.Name.LocalName == "ReferenceOutputAssembly")?.Value;
            if (string.Equals(outputItemType, "Analyzer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(refOutAsm, "false", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var refPath = Path.GetFullPath(Path.Combine(projectDir, include.Replace('\\', Path.DirectorySeparatorChar)));
            if (!File.Exists(refPath) || !visited.Add(refPath)) { continue; }

            LoadProjectAssetsJson(refPath, byFileName, isManagedAssembly);
            LoadTransitiveProjectReferences(refPath, byFileName, visited, isManagedAssembly, ct);

            var refAsmName = Path.GetFileNameWithoutExtension(refPath);
            var key = refAsmName + ".dll";
            if (byFileName.ContainsKey(key)) { continue; }

            var refDir = Path.GetDirectoryName(refPath);
            if (string.IsNullOrWhiteSpace(refDir)) { continue; }

            var trees = RoslynProjectBindingsGenerator.ParseProjectSourcesWithImplicitUsings(refDir, ct);
            if (trees.Count == 0) { continue; }

            var compilation = CSharpCompilation.Create(
                refAsmName,
                trees,
                byFileName.Values,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            byFileName[key] = compilation.ToMetadataReference();
        }
    }

    private static void LoadProjectAssetsJson(
        string csprojPath,
        Dictionary<string, MetadataReference> byFileName,
        Func<string, bool> isManagedAssembly)
    {
        var assetsPath = LocateProjectAssetsJson(csprojPath);
        if (assetsPath is null) { return; }

        try
        {
            using var stream = File.OpenRead(assetsPath);
            using var doc = JsonDocument.Parse(stream);
            var root = doc.RootElement;
            if (!root.TryGetProperty("packageFolders", out var foldersEl)
                || !root.TryGetProperty("targets", out var targetsEl))
            {
                return;
            }

            var packageFolders = new List<string>();
            foreach (var pf in foldersEl.EnumerateObject())
            {
                if (Directory.Exists(pf.Name)) { packageFolders.Add(pf.Name); }
            }

            if (packageFolders.Count == 0) { return; }

            foreach (var target in targetsEl.EnumerateObject())
            {
                foreach (var lib in target.Value.EnumerateObject())
                {
                    if (!lib.Value.TryGetProperty("type", out var typeEl)
                        || !string.Equals(typeEl.GetString(), "package", StringComparison.OrdinalIgnoreCase)
                        || !lib.Value.TryGetProperty("compile", out var compileEl))
                    {
                        continue;
                    }

                    var slash = lib.Name.IndexOf('/');
                    if (slash <= 0 || slash >= lib.Name.Length - 1) { continue; }
                    var pkgId = lib.Name[..slash].ToLowerInvariant();
                    var pkgVer = lib.Name[(slash + 1)..];

                    foreach (var comp in compileEl.EnumerateObject())
                    {
                        if (comp.Name.EndsWith("/_._", StringComparison.Ordinal) || !comp.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var fileName = Path.GetFileName(comp.Name);
                        if (byFileName.ContainsKey(fileName)) { continue; }

                        var relPath = comp.Name.Replace('/', Path.DirectorySeparatorChar);
                        foreach (var folder in packageFolders)
                        {
                            var fullDll = Path.Combine(folder, pkgId, pkgVer, relPath);
                            if (File.Exists(fullDll) && isManagedAssembly(fullDll))
                            {
                                byFileName[fileName] = MetadataReference.CreateFromFile(fullDll);
                                break;
                            }
                        }
                    }
                }

                break;
            }
        }
        catch { /* Best-effort NuGet compile reference discovery. */ }
    }

    private static string? LocateProjectAssetsJson(string csprojPath)
    {
        var projectDir = Path.GetDirectoryName(csprojPath);
        if (string.IsNullOrWhiteSpace(projectDir)) { return null; }

        var direct = Path.Combine(projectDir, "obj", "project.assets.json");
        if (File.Exists(direct)) { return direct; }

        var projectName = Path.GetFileNameWithoutExtension(csprojPath);
        for (var dir = new DirectoryInfo(projectDir); dir is not null; dir = dir.Parent)
        {
            var artifactsObj = Path.Combine(dir.FullName, "artifacts", "obj", projectName, "project.assets.json");
            if (File.Exists(artifactsObj)) { return artifactsObj; }
        }

        return null;
    }
}
