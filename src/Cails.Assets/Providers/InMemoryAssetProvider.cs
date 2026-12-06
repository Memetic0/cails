using System.Collections.Frozen;
using Cails.Assets.Http;
using Cails.Assets.Providers.Types;

namespace Cails.Assets.Providers;

/// <summary>
/// Immutable O(1) in-memory <see cref="IAssetProvider"/> suitable for embedded assets and headless testing.
/// </summary>
public sealed class InMemoryAssetProvider : IAssetProvider
{
    private readonly FrozenDictionary<string, AssetEntry> _assets;

    /// <summary>
    /// Initializes a new instance of the <see cref="InMemoryAssetProvider"/> class.
    /// </summary>
    /// <param name="entries">Map of asset paths (with or without leading slash) to entries.</param>
    public InMemoryAssetProvider(IEnumerable<KeyValuePair<string, AssetEntry>> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var dict = new Dictionary<string, AssetEntry>(StringComparer.Ordinal);
        foreach (var (rawKey, entry) in entries)
        {
            var key = rawKey.StartsWith('/') ? rawKey : "/" + rawKey.TrimStart('/');
            var normalizedEntry = string.IsNullOrWhiteSpace(entry.ETag)
                ? entry with { ETag = BrotliAssetDecoder.ComputeETag(entry.Content.Span) }
                : entry;
            dict[key] = normalizedEntry;
        }

        _assets = dict.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public ValueTask<AssetEntry?> TryGetAsync(string normalizedPath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(_assets.TryGetValue(normalizedPath, out var entry) ? entry : null);
    }
}
