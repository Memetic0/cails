namespace Cails.Assets.Providers.Types;

/// <summary>
/// Represents a single asset payload returned by an <see cref="IAssetProvider"/>.
/// </summary>
/// <param name="Content">Raw or Brotli-compressed asset bytes.</param>
/// <param name="ContentType">Optional explicit MIME type; inferred from path when null.</param>
/// <param name="ETag">Optional strong HTTP ETag; computed from SHA-256 when null.</param>
/// <param name="IsBrotliCompressed">Whether <paramref name="Content"/> is pre-compressed with Brotli.</param>
public sealed record AssetEntry(
    ReadOnlyMemory<byte> Content,
    string? ContentType = null,
    string? ETag = null,
    bool IsBrotliCompressed = false);
