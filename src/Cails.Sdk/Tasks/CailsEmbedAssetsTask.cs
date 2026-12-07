using Cails.Sdk.Assets;
using Microsoft.Build.Framework;

namespace Cails.Sdk.Tasks;

/// <summary>
/// MSBuild task that incrementally Brotli-compresses frontend assets, computes SHA-256 ETags,
/// stages manifest resources, and emits <c>CailsEmbeddedAssets.g.cs</c> with zero runtime reflection.
/// </summary>
public sealed class CailsEmbedAssetsTask : ITask
{
    /// <inheritdoc />
    public IBuildEngine? BuildEngine { get; set; }

    /// <inheritdoc />
    public ITaskHost? HostObject { get; set; }

    /// <summary>Gets or sets an optional root directory whose files are embedded when <see cref="AssetFiles"/> is empty.</summary>
    public string? AssetsDirectory { get; set; }

    /// <summary>Gets or sets explicit <c>CailsAssets</c> MSBuild items to embed.</summary>
    public ITaskItem[]? AssetFiles { get; set; }

    /// <summary>Gets or sets the intermediate directory where compressed resources and <c>embed.cache</c> are staged.</summary>
    [Required]
    public string IntermediateDirectory { get; set; } = string.Empty;

    /// <summary>Gets or sets the output path for the generated <c>CailsEmbeddedAssets.g.cs</c> source file.</summary>
    [Required]
    public string GeneratedSourcePath { get; set; } = string.Empty;

    /// <summary>Gets the staged <c>EmbeddedResource</c> items ready to attach to the compilation.</summary>
    [Output]
    public ITaskItem[] EmbeddedResources { get; private set; } = [];

    /// <summary>Gets the number of assets hashed and compressed during this invocation.</summary>
    [Output]
    public int RecompressedCount { get; private set; }

    /// <summary>Gets the number of unchanged assets reused from the incremental cache.</summary>
    [Output]
    public int ReusedCount { get; private set; }

    /// <inheritdoc />
    public bool Execute()
    {
        var inputs = CollectInputs();
        if (inputs.Count == 0)
        {
            EmbeddedResources = [];
            RecompressedCount = 0;
            ReusedCount = 0;
            return true;
        }

        var (entries, recompressed, reused) = AssetStampCache.Process(inputs, IntermediateDirectory);
        EmbeddedAssetsCodeEmitter.WriteIfChanged(GeneratedSourcePath, entries);

        EmbeddedResources = entries.Select(static entry => (ITaskItem)new SimpleTaskItem(
            entry.StagedFilePath,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["LogicalName"] = entry.ResourceName,
                ["ManifestResourceName"] = entry.ResourceName,
                ["Type"] = "Non-Resx",
                ["WithCulture"] = "false",
            })).ToArray();

        RecompressedCount = recompressed;
        ReusedCount = reused;
        return true;
    }

    private List<(string Route, string FullPath)> CollectInputs()
    {
        var collected = new Dictionary<string, string>(StringComparer.Ordinal);
        var normalizedAssetsDir = string.IsNullOrWhiteSpace(AssetsDirectory)
            ? null
            : AssetsDirectory.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        var rootDir = string.IsNullOrWhiteSpace(normalizedAssetsDir) ? null : Path.GetFullPath(normalizedAssetsDir);
        var rootPrefix = rootDir is null
            ? null
            : rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        if (AssetFiles is { Length: > 0 })
        {
            foreach (var item in AssetFiles)
            {
                var fullPath = Path.GetFullPath(item.ItemSpec.Replace('\\', Path.DirectorySeparatorChar));
                if (!File.Exists(fullPath)) { continue; }

                var route = item.GetMetadata("Route");
                if (string.IsNullOrWhiteSpace(route))
                {
                    route = rootDir is not null && rootPrefix is not null && fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)
                        ? Path.GetRelativePath(rootDir, fullPath)
                        : Path.GetFileName(fullPath);
                }

                collected[route.Replace('\\', '/')] = fullPath;
            }
        }
        else if (rootDir is not null && Directory.Exists(rootDir))
        {
            foreach (var file in Directory.EnumerateFiles(rootDir, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(rootDir, file).Replace('\\', '/');
                collected[rel] = Path.GetFullPath(file);
            }
        }

        return collected.Select(kvp => (kvp.Key, kvp.Value)).ToList();
    }
}
