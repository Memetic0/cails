using Cails.Assets.Http;
using Cails.Assets.Providers.Types;

namespace Cails.Assets.Providers;

/// <summary>
/// Disk-backed <see cref="IAssetProvider"/> strictly confined to a canonical root directory.
/// </summary>
public sealed class PhysicalDirectoryAssetProvider : IAssetProvider
{
    private readonly string _rootFullPath;

    /// <summary>
    /// Initializes a new instance of the <see cref="PhysicalDirectoryAssetProvider"/> class.
    /// </summary>
    /// <param name="rootDirectory">Root directory containing static web assets.</param>
    public PhysicalDirectoryAssetProvider(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        var full = Path.GetFullPath(rootDirectory);
        _rootFullPath = full.EndsWith(Path.DirectorySeparatorChar) ? full : full + Path.DirectorySeparatorChar;
    }

    /// <inheritdoc />
    public async ValueTask<AssetEntry?> TryGetAsync(string normalizedPath, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(normalizedPath) || !normalizedPath.StartsWith('/'))
        {
            return null;
        }

        var relative = normalizedPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var candidate = Path.GetFullPath(Path.Combine(_rootFullPath, relative));
        if (!candidate.StartsWith(_rootFullPath, StringComparison.Ordinal) || !File.Exists(candidate))
        {
            return null;
        }

        var bytes = await File.ReadAllBytesAsync(candidate, ct).ConfigureAwait(false);
        return new AssetEntry(bytes, ETag: BrotliAssetDecoder.ComputeETag(bytes));
    }
}
