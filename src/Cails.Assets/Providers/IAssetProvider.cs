using Cails.Assets.Providers.Types;

namespace Cails.Assets.Providers;

/// <summary>
/// Abstraction over an in-memory, embedded, or disk-backed static asset source.
/// </summary>
public interface IAssetProvider
{
    /// <summary>
    /// Attempts to retrieve an asset by its normalized leading-slash path (e.g., <c>/index.html</c>).
    /// </summary>
    /// <param name="normalizedPath">Normalized path beginning with <c>/</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The matching <see cref="AssetEntry"/>, or <see langword="null"/> if absent.</returns>
    ValueTask<AssetEntry?> TryGetAsync(string normalizedPath, CancellationToken ct = default);
}
