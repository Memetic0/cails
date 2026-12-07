using Cails.Assets.Middleware;
using Cails.Assets.Pipeline.Types;

namespace Cails.Assets.Blobs;

/// <summary>
/// <see cref="IAssetMiddleware"/> serving in-memory binary payloads from <see cref="IBlobStore"/> at <c>/__blob/{token}</c>.
/// </summary>
public sealed class BlobAssetMiddleware : IAssetMiddleware
{
    private readonly IBlobStore _blobStore;
    private static readonly IReadOnlyDictionary<string, string> HardenedBlobHeaders =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Cache-Control"] = "no-store",
            ["X-Content-Type-Options"] = "nosniff",
            ["Content-Security-Policy"] = "sandbox; default-src 'none'",
            ["Cross-Origin-Resource-Policy"] = "same-origin",
        };

    /// <summary>
    /// Initializes a new instance of the <see cref="BlobAssetMiddleware"/> class.
    /// </summary>
    /// <param name="blobStore">Target in-memory blob store.</param>
    public BlobAssetMiddleware(IBlobStore blobStore)
    {
        _blobStore = blobStore ?? throw new ArgumentNullException(nameof(blobStore));
    }

    /// <inheritdoc />
    public ValueTask<AssetResponse> InvokeAsync(
        AssetRequest request,
        Func<AssetRequest, CancellationToken, ValueTask<AssetResponse>> nextHandler,
        CancellationToken ct = default)
    {
        var prefix = _blobStore.RoutePrefix.EndsWith('/') ? _blobStore.RoutePrefix : _blobStore.RoutePrefix + "/";
        var path = request.Uri.AbsolutePath;
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            return nextHandler(request, ct);
        }

        if (request.TryGetHeader("Sec-Fetch-Site", out var fetchSite)
            && string.Equals(fetchSite, "cross-site", StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.FromResult(AssetResponse.Status(403, "Cross-Site Blob Access Forbidden", HardenedBlobHeaders));
        }

        var isGet = string.Equals(request.Method, "GET", StringComparison.OrdinalIgnoreCase);
        var isHead = string.Equals(request.Method, "HEAD", StringComparison.OrdinalIgnoreCase);
        if (!isGet && !isHead)
        {
            return ValueTask.FromResult(AssetResponse.Status(405, "Method Not Allowed", HardenedBlobHeaders));
        }

        var token = path[prefix.Length..];
        if (string.IsNullOrWhiteSpace(token) || token.Contains('/'))
        {
            return ValueTask.FromResult(AssetResponse.Status(404, "Blob Not Found", HardenedBlobHeaders));
        }

        var found = isHead
            ? _blobStore.TryPeek(token, out var entry)
            : _blobStore.TryTake(token, out entry);
        if (!found || entry is null)
        {
            return ValueTask.FromResult(AssetResponse.Status(404, "Blob Not Found", HardenedBlobHeaders));
        }

        return ValueTask.FromResult(new AssetResponse(
            200,
            entry.ContentType ?? "application/octet-stream",
            isHead ? ReadOnlyMemory<byte>.Empty : entry.Content,
            HardenedBlobHeaders));
    }
}
