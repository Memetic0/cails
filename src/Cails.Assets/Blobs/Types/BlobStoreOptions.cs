namespace Cails.Assets.Blobs.Types;

/// <summary>
/// Configuration options governing memory cap, TTL, and route prefix of <see cref="BlobStore"/>.
/// </summary>
public sealed class BlobStoreOptions
{
    /// <summary>Gets or sets the maximum aggregate in-memory bytes allowed across all active blobs (default 64 MB).</summary>
    public long MaxTotalBytes { get; set; } = 64L * 1024 * 1024;

    /// <summary>Gets or sets the default expiration lifetime of registered blobs.</summary>
    public TimeSpan DefaultTtl { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Gets or sets the URL path prefix handled by <see cref="BlobAssetMiddleware"/>.</summary>
    public string RoutePrefix { get; set; } = "/__blob/";

    /// <summary>Gets or sets the periodic background expiration sweep interval (set to <see cref="TimeSpan.Zero"/> to disable).</summary>
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromSeconds(30);
}
