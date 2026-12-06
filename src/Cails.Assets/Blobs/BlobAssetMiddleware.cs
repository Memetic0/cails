using Cails.Assets.Middleware;
using Cails.Assets.Pipeline.Types;

namespace Cails.Assets.Blobs;

/// <summary>
/// <see cref="IAssetMiddleware"/> serving in-memory binary payloads from <see cref="IBlobStore"/> at <c>/__blob/{token}</c>.
/// </summary>
public sealed class BlobAssetMiddleware : IAssetMiddleware
{
    private readonly IBlobStore _blobStore;
    private static readonly IReadOnlyDictionary<string, string> NoCacheHeaders =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Cache-Control"] = "no-store",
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

        var token = path[prefix.Length..];
        if (string.IsNullOrWhiteSpace(token) || token.Contains('/') || !_blobStore.TryTake(token, out var entry) || entry is null)
        {
            return ValueTask.FromResult(AssetResponse.Status(404, "Blob Not Found"));
        }

        return ValueTask.FromResult(new AssetResponse(
            200,
            entry.ContentType ?? "application/octet-stream",
            entry.Content,
            NoCacheHeaders));
    }
}
