using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Reflection;
using Cails.Assets.Providers.Types;

namespace Cails.Assets.Providers;

/// <summary>
/// NativeAOT-safe O(1) <see cref="IAssetProvider"/> backed by compile-time embedded manifest resources.
/// </summary>
public sealed class EmbeddedAssetProvider : IAssetProvider
{
    private readonly Assembly _resourceAssembly;
    private readonly FrozenDictionary<string, EmbeddedAssetInfo> _manifest;
    private readonly ConcurrentDictionary<string, AssetEntry> _cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="EmbeddedAssetProvider"/> class.
    /// </summary>
    /// <param name="resourceAssembly">Assembly containing the embedded asset manifest resources.</param>
    /// <param name="manifest">Compile-time map of normalized routes (e.g. <c>/index.html</c>) to resource descriptors.</param>
    public EmbeddedAssetProvider(Assembly resourceAssembly, FrozenDictionary<string, EmbeddedAssetInfo> manifest)
    {
        ArgumentNullException.ThrowIfNull(resourceAssembly);
        ArgumentNullException.ThrowIfNull(manifest);
        _resourceAssembly = resourceAssembly;
        _manifest = manifest;
    }

    /// <summary>Gets the number of embedded routes registered in this provider.</summary>
    public int Count => _manifest.Count;

    /// <summary>Gets all normalized routes registered in this provider.</summary>
    public IReadOnlyCollection<string> Routes => _manifest.Keys;

    /// <inheritdoc />
    public ValueTask<AssetEntry?> TryGetAsync(string normalizedPath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(normalizedPath))
        {
            return ValueTask.FromResult<AssetEntry?>(null);
        }

        var key = normalizedPath.StartsWith('/') ? normalizedPath : "/" + normalizedPath;
        if (_cache.TryGetValue(key, out var cached))
        {
            return ValueTask.FromResult<AssetEntry?>(cached);
        }

        if (!_manifest.TryGetValue(key, out var info))
        {
            return ValueTask.FromResult<AssetEntry?>(null);
        }

        ReadOnlyMemory<byte> payload;
        if (info.ContentFactory is not null)
        {
            payload = info.ContentFactory();
        }
        else
        {
            using var stream = _resourceAssembly.GetManifestResourceStream(info.ResourceName);
            if (stream is null)
            {
                return ValueTask.FromResult<AssetEntry?>(null);
            }

            var buffer = new byte[stream.Length];
            var read = 0;
            while (read < buffer.Length)
            {
                var chunk = stream.Read(buffer, read, buffer.Length - read);
                if (chunk == 0) { break; }
                read += chunk;
            }

            payload = read == buffer.Length ? buffer : buffer.AsMemory(0, read);
        }

        var entry = new AssetEntry(
            payload,
            info.ContentType,
            info.ETag,
            info.IsBrotliCompressed);

        _cache.TryAdd(key, entry);
        return ValueTask.FromResult<AssetEntry?>(entry);
    }
}
