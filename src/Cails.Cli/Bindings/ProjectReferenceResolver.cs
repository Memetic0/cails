using System.Reflection;
using System.Reflection.PortableExecutable;
using Cails.Assets.Pipeline;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Hosting;
using Microsoft.CodeAnalysis;

namespace Cails.Cli.Bindings;

/// <summary>
/// Resolves BCL, Cails runtime, and project output <see cref="MetadataReference"/> assemblies
/// for fast in-process Roslyn binding generation and incremental dev builds.
/// </summary>
public static class ProjectReferenceResolver
{
    private static readonly Lazy<Dictionary<string, MetadataReference>> CachedBclReferences =
        new(LoadRuntimeBclReferences, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Collects deduplicated <see cref="MetadataReference"/> instances for <paramref name="csprojPath"/>.</summary>
    public static IReadOnlyList<MetadataReference> Resolve(string csprojPath, string? builtOutputDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(csprojPath);

        var byFileName = new Dictionary<string, MetadataReference>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, reference) in CachedBclReferences.Value)
        {
            byFileName[name] = reference;
        }

        AddAssemblyIfPresent(byFileName, typeof(CailsApp).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(IPlatformHost).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(IAssetPipeline).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(Microsoft.Extensions.DependencyInjection.IServiceCollection).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(Microsoft.Extensions.DependencyInjection.ServiceCollection).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(Microsoft.Extensions.Configuration.IConfiguration).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(Microsoft.Extensions.Configuration.ConfigurationManager).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(Microsoft.Extensions.Logging.ILogger).Assembly);
        AddAssemblyIfPresent(byFileName, typeof(Microsoft.Extensions.Logging.LoggerFactory).Assembly);

        var targetAssemblyFile = Path.GetFileNameWithoutExtension(csprojPath) + ".dll";
        if (!string.IsNullOrWhiteSpace(builtOutputDirectory) && Directory.Exists(builtOutputDirectory))
        {
            foreach (var dll in Directory.EnumerateFiles(builtOutputDirectory, "*.dll", SearchOption.TopDirectoryOnly))
            {
                var name = Path.GetFileName(dll);
                if (string.Equals(name, targetAssemblyFile, StringComparison.OrdinalIgnoreCase)
                    || byFileName.ContainsKey(name))
                {
                    continue;
                }

                if (IsManagedAssembly(dll))
                {
                    byFileName[name] = MetadataReference.CreateFromFile(dll);
                }
            }
        }

        MsBuildAssetsReferenceLoader.LoadProjectAndNuGetReferences(csprojPath, byFileName, IsManagedAssembly);
        return byFileName.Values.ToArray();
    }

    private static Dictionary<string, MetadataReference> LoadRuntimeBclReferences()
    {
        var map = new Dictionary<string, MetadataReference>(StringComparer.OrdinalIgnoreCase);
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location);
        if (string.IsNullOrWhiteSpace(runtimeDir) || !Directory.Exists(runtimeDir))
        {
            return map;
        }

        foreach (var dll in Directory.EnumerateFiles(runtimeDir, "*.dll", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(dll);
            if (!name.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(name, "netstandard.dll", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(name, "mscorlib.dll", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (IsManagedAssembly(dll))
            {
                map[name] = MetadataReference.CreateFromFile(dll);
            }
        }

        return map;
    }

    private static bool IsManagedAssembly(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var pe = new PEReader(stream);
            return pe.HasMetadata;
        }
        catch (IOException)
        {
            return false;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }

    private static void AddAssemblyIfPresent(Dictionary<string, MetadataReference> byFileName, Assembly assembly)
    {
        if (!string.IsNullOrWhiteSpace(assembly.Location) && File.Exists(assembly.Location))
        {
            var name = Path.GetFileName(assembly.Location);
            byFileName[name] = MetadataReference.CreateFromFile(assembly.Location);
        }
    }
}
