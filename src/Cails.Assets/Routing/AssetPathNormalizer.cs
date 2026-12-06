using Cails.Assets.Routing.Types;

namespace Cails.Assets.Routing;

/// <summary>
/// Normalizes asset URI paths while blocking raw or URL-encoded directory traversal attempts
/// prior to .NET <see cref="Uri"/> dot-segment canonicalization.
/// </summary>
public static class AssetPathNormalizer
{
    /// <summary>
    /// Normalizes a URI's path against a default document name (such as <c>index.html</c>).
    /// </summary>
    /// <param name="uri">Incoming asset URI.</param>
    /// <param name="defaultDocument">Default document filename for directory paths.</param>
    public static NormalizedAssetPath Normalize(Uri uri, string defaultDocument = "index.html")
    {
        ArgumentNullException.ThrowIfNull(uri);

        var rawOriginalPath = ExtractOriginalPath(uri);
        if (HasUnsafeRawOrDecodedTraversal(rawOriginalPath)
            || HasUnsafeRawOrDecodedTraversal(uri.AbsolutePath))
        {
            return new NormalizedAssetPath(true, string.Empty, false);
        }

        var decoded = Uri.UnescapeDataString(uri.AbsolutePath);
        if (string.IsNullOrEmpty(decoded) || decoded == "/")
        {
            return new NormalizedAssetPath(false, "/" + defaultDocument.TrimStart('/'), true);
        }

        var segments = decoded.Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (var seg in segments)
        {
            if (seg == "." || seg == "..")
            {
                return new NormalizedAssetPath(true, string.Empty, false);
            }
        }

        var endsWithSlash = decoded.EndsWith('/');
        var joined = "/" + string.Join('/', segments);
        if (endsWithSlash)
        {
            return new NormalizedAssetPath(false, $"{joined}/{defaultDocument.TrimStart('/')}", true);
        }

        var lastSegment = segments[^1];
        var hasExtension = lastSegment.Contains('.') && !lastSegment.StartsWith('.');
        return new NormalizedAssetPath(false, joined, !hasExtension);
    }

    private static string ExtractOriginalPath(Uri uri)
    {
        var original = uri.OriginalString;
        var schemeSep = original.IndexOf("://", StringComparison.Ordinal);
        var pathStart = schemeSep >= 0
            ? original.IndexOf('/', schemeSep + 3)
            : 0;
        if (pathStart < 0)
        {
            return "/";
        }

        var pathEnd = original.IndexOfAny(['?', '#'], pathStart);
        return pathEnd >= 0 ? original[pathStart..pathEnd] : original[pathStart..];
    }

    private static bool HasUnsafeRawOrDecodedTraversal(string rawPath)
    {
        if (ContainsTraversalToken(rawPath))
        {
            return true;
        }

        var decodedOnce = Uri.UnescapeDataString(rawPath);
        if (ContainsTraversalToken(decodedOnce))
        {
            return true;
        }

        var decodedTwice = Uri.UnescapeDataString(decodedOnce);
        return ContainsTraversalToken(decodedTwice);
    }

    private static bool ContainsTraversalToken(string path)
        => path.Contains('\0')
           || path.Contains('\\')
           || path.Contains("/..", StringComparison.Ordinal)
           || path.Contains("../", StringComparison.Ordinal)
           || path == "..";
}
