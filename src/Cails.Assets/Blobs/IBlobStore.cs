using Cails.Assets.Blobs.Types;
using Cails.Assets.Providers.Types;

namespace Cails.Assets.Blobs;

/// <summary>
/// In-memory binary blob store enabling zero-base64 large binary transfers over the custom asset URI scheme.
/// </summary>
public interface IBlobStore
{
    /// <summary>Gets the current aggregate bytes held in memory across all active blobs.</summary>
    long CurrentTotalBytes { get; }

    /// <summary>Gets the route prefix served by this blob store (e.g., <c>/__blob/</c>).</summary>
    string RoutePrefix { get; }

    /// <summary>
    /// Stores a binary payload under a 128-bit random token and returns its retrieval ticket.
    /// </summary>
    /// <param name="data">Raw binary payload.</param>
    /// <param name="contentType">MIME content type (defaults to <c>application/octet-stream</c>).</param>
    /// <param name="consumeOnce">Whether reading the blob immediately evicts it from memory.</param>
    /// <param name="ttl">Optional custom TTL overriding the store default.</param>
    BlobTicketPayload Register(
        ReadOnlyMemory<byte> data,
        string contentType = "application/octet-stream",
        bool consumeOnce = true,
        TimeSpan? ttl = null);

    /// <summary>
    /// Attempts to inspect a stored blob by its token without consuming <c>consumeOnce</c> entries.
    /// </summary>
    /// <param name="token">128-bit hex token.</param>
    /// <param name="entry">Matching asset entry when found and unexpired.</param>
    bool TryPeek(string token, out AssetEntry? entry);

    /// <summary>
    /// Attempts to retrieve a stored blob by its token, evicting it if expired or marked <c>consumeOnce</c>.
    /// </summary>
    /// <param name="token">128-bit hex token.</param>
    /// <param name="entry">Matching asset entry when found and unexpired.</param>
    bool TryTake(string token, out AssetEntry? entry);

    /// <summary>Evicts all expired blobs from memory and returns the number of entries removed.</summary>
    int PurgeExpired();
}
