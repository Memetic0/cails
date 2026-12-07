using Cails.Sdk.Bindings;
using Microsoft.Build.Framework;

namespace Cails.Sdk.Tasks;

/// <summary>
/// MSBuild task synchronizing generated TypeScript bindings to disk via <see cref="TypeScriptAtomicWriter"/>.
/// </summary>
public sealed class CailsEmitTypeScriptBindingsTask : ITask
{
    /// <inheritdoc />
    public IBuildEngine? BuildEngine { get; set; }

    /// <inheritdoc />
    public ITaskHost? HostObject { get; set; }

    /// <summary>Gets or sets the target directory where <c>.ts</c> binding files are emitted.</summary>
    [Required]
    public string OutputDirectory { get; set; } = string.Empty;

    /// <summary>Gets or sets generated binding items with <c>RelativePath</c> and <c>Content</c> metadata.</summary>
    public ITaskItem[]? BindingFiles { get; set; }

    /// <summary>Gets or sets an optional compiled assembly path containing <c>Cails.Binding:*</c> assembly metadata.</summary>
    public string? AssemblyPath { get; set; }

    /// <summary>Gets or sets whether stale <c>.ts</c> files in <see cref="OutputDirectory"/> should be deleted.</summary>
    public bool PruneOrphans { get; set; } = true;

    /// <summary>Gets the number of files written or deleted during execution.</summary>
    [Output]
    public int FilesChanged { get; private set; }

    /// <inheritdoc />
    public bool Execute()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (BindingFiles is not null)
        {
            foreach (var item in BindingFiles)
            {
                var rel = item.GetMetadata("RelativePath");
                if (string.IsNullOrWhiteSpace(rel)) { rel = item.ItemSpec; }
                var content = item.GetMetadata("Content");
                map[rel] = content;
            }
        }

        if (map.Count == 0 && !string.IsNullOrWhiteSpace(AssemblyPath) && File.Exists(AssemblyPath))
        {
            foreach (var (rel, content) in AssemblyBindingsExtractor.Extract(AssemblyPath))
            {
                map[rel] = content;
            }
        }

        FilesChanged = TypeScriptAtomicWriter.WriteAll(OutputDirectory, map, PruneOrphans);
        return true;
    }
}
