using System.Collections;
using Microsoft.Build.Framework;

namespace Cails.Sdk.Tasks;

/// <summary>
/// Minimal <see cref="ITaskItem"/> implementation avoiding a runtime dependency on <c>Microsoft.Build.Utilities.Core</c>.
/// </summary>
internal sealed class SimpleTaskItem : ITaskItem
{
    private readonly Dictionary<string, string> _metadata;

    public SimpleTaskItem(string itemSpec, IDictionary<string, string>? metadata = null)
    {
        ItemSpec = itemSpec;
        _metadata = metadata is null
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(metadata, StringComparer.OrdinalIgnoreCase);
    }

    public string ItemSpec { get; set; }

    public ICollection MetadataNames => _metadata.Keys;

    public int MetadataCount => _metadata.Count;

    public IDictionary CloneCustomMetadata() => new Dictionary<string, string>(_metadata, StringComparer.OrdinalIgnoreCase);

    public void CopyMetadataTo(ITaskItem destinationItem)
    {
        ArgumentNullException.ThrowIfNull(destinationItem);
        foreach (var (key, value) in _metadata)
        {
            destinationItem.SetMetadata(key, value);
        }
    }

    public string GetMetadata(string metadataName)
        => _metadata.TryGetValue(metadataName, out var value) ? value : string.Empty;

    public void RemoveMetadata(string metadataName) => _metadata.Remove(metadataName);

    public void SetMetadata(string metadataName, string metadataValue) => _metadata[metadataName] = metadataValue;
}
