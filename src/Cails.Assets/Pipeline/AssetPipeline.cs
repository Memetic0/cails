using Cails.Assets.Http;
using Cails.Assets.Http.Types;
using Cails.Assets.Middleware;
using Cails.Assets.Mime;
using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
using Cails.Assets.Routing;

namespace Cails.Assets.Pipeline;

/// <summary>
/// Default in-memory <see cref="IAssetPipeline"/> supporting middleware, traversal protection, SPA fallback,
/// ETag/304, Range/206, transparent Brotli decoding, and automatic HTML CSP headers.
/// </summary>
public sealed class AssetPipeline : IAssetPipeline
{
    private readonly IAssetProvider _provider;
    private readonly IMimeTypeResolver _mimeResolver;
    private readonly AssetPipelineOptions _options;
    private readonly Func<AssetRequest, CancellationToken, ValueTask<AssetResponse>> _pipeline;

    /// <summary>
    /// Initializes a new instance of the <see cref="AssetPipeline"/> class.
    /// </summary>
    /// <param name="provider">Primary static asset provider.</param>
    /// <param name="options">Optional pipeline configuration.</param>
    /// <param name="middlewares">Optional ordered middleware components.</param>
    /// <param name="mimeResolver">Optional custom MIME type resolver.</param>
    public AssetPipeline(
        IAssetProvider provider,
        AssetPipelineOptions? options = null,
        IEnumerable<IAssetMiddleware>? middlewares = null,
        IMimeTypeResolver? mimeResolver = null)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _options = options ?? new AssetPipelineOptions();
        _mimeResolver = mimeResolver ?? MimeTypeRegistry.Default;

        Func<AssetRequest, CancellationToken, ValueTask<AssetResponse>> terminal = ServeAssetAsync;
        if (middlewares is not null)
        {
            foreach (var middleware in middlewares.Reverse())
            {
                var next = terminal;
                var current = middleware;
                terminal = (req, ct) => current.InvokeAsync(req, next, ct);
            }
        }

        _pipeline = terminal;
    }

    /// <inheritdoc />
    public ValueTask<AssetResponse> HandleAsync(AssetRequest request, CancellationToken ct = default)
        => _pipeline(request, ct);

    private async ValueTask<AssetResponse> ServeAssetAsync(AssetRequest request, CancellationToken ct)
    {
        var normalized = AssetPathNormalizer.Normalize(request.Uri, _options.DefaultDocument);
        if (normalized.IsForbiddenTraversal) { return AssetResponse.Status(403, "Forbidden"); }

        var (resolvedPath, entry) = await ResolveEntryAsync(normalized.Path, normalized.IsExtensionlessRoute, ct).ConfigureAwait(false);
        if (entry is null) { return AssetResponse.Status(404, "Not Found"); }

        var contentType = entry.ContentType ?? _mimeResolver.Resolve(resolvedPath);
        var etag = entry.ETag ?? BrotliAssetDecoder.ComputeETag(entry.Content.Span);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ETag"] = etag,
            ["Accept-Ranges"] = "bytes",
            ["X-Content-Type-Options"] = "nosniff",
        };

        if (contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/xhtml+xml", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("image/svg+xml", StringComparison.OrdinalIgnoreCase))
        {
            headers["Content-Security-Policy"] = _options.GetEffectiveContentSecurityPolicy();
        }

        if (request.TryGetHeader("If-None-Match", out var ifNoneMatch) && ETagMatches(ifNoneMatch, etag))
        {
            return new AssetResponse(304, contentType, ReadOnlyMemory<byte>.Empty, headers);
        }

        var isHead = string.Equals(request.Method, "HEAD", StringComparison.OrdinalIgnoreCase);
        var hasRange = request.TryGetHeader("Range", out var rangeHeader);
        if (isHead && !hasRange) { return new AssetResponse(200, contentType, ReadOnlyMemory<byte>.Empty, headers); }

        ReadOnlyMemory<byte> rawBody;
        try
        {
            rawBody = entry.IsBrotliCompressed
                ? BrotliAssetDecoder.Decompress(entry.Content, _options.MaxDecompressedAssetBytes)
                : entry.Content;
        }
        catch (InvalidDataException)
        {
            return AssetResponse.Status(413, "Payload Too Large", headers);
        }

        if (hasRange)
        {
            var range = ByteRangeParser.Parse(rangeHeader, rawBody.Length);
            if (range.Status == ByteRangeParseStatus.Unsatisfiable)
            {
                headers["Content-Range"] = $"bytes */{rawBody.Length}";
                return AssetResponse.Status(416, "Range Not Satisfiable", headers);
            }

            if (range.Status == ByteRangeParseStatus.Valid)
            {
                headers["Content-Range"] = $"bytes {range.Start}-{range.End}/{range.TotalLength}";
                var slice = isHead ? ReadOnlyMemory<byte>.Empty : rawBody.Slice(range.Start, range.Length);
                return new AssetResponse(206, contentType, slice, headers);
            }
        }

        return new AssetResponse(200, contentType, isHead ? ReadOnlyMemory<byte>.Empty : rawBody, headers);
    }

    private async ValueTask<(string Path, AssetEntry? Entry)> ResolveEntryAsync(
        string normalizedPath,
        bool isExtensionlessRoute,
        CancellationToken ct)
    {
        var exact = await _provider.TryGetAsync(normalizedPath, ct).ConfigureAwait(false);
        if (exact is not null)
        {
            return (normalizedPath, exact);
        }

        if (isExtensionlessRoute)
        {
            var nestedIndex = $"{normalizedPath.TrimEnd('/')}/{_options.DefaultDocument.TrimStart('/')}";
            var nested = await _provider.TryGetAsync(nestedIndex, ct).ConfigureAwait(false);
            if (nested is not null)
            {
                return (nestedIndex, nested);
            }

            if (_options.EnableSpaFallback)
            {
                var fallbackPath = _options.SpaFallbackDocument.StartsWith('/')
                    ? _options.SpaFallbackDocument
                    : "/" + _options.SpaFallbackDocument;
                var fallback = await _provider.TryGetAsync(fallbackPath, ct).ConfigureAwait(false);
                if (fallback is not null)
                {
                    return (fallbackPath, fallback);
                }
            }
        }

        return (normalizedPath, null);
    }

    private static bool ETagMatches(string? ifNoneMatch, string etag)
    {
        if (string.IsNullOrWhiteSpace(ifNoneMatch)) { return false; }

        foreach (var candidate in ifNoneMatch.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (candidate == "*" || string.Equals(candidate, etag, StringComparison.Ordinal)) { return true; }
        }

        return false;
    }
}
