namespace Cails.Platform.Abstractions.WebView.Types;

/// <summary>
/// Represents an in-memory response returned to an intercepted WebView asset request.
/// </summary>
/// <param name="StatusCode">HTTP status code (e.g., 200, 206, 304, 404).</param>
/// <param name="ContentType">MIME content type including charset where applicable.</param>
/// <param name="Body">Response payload bytes.</param>
/// <param name="Headers">Optional additional response headers (ETag, CSP, Content-Range, etc.).</param>
public sealed record WebViewAssetResponse(
    int StatusCode,
    string ContentType,
    ReadOnlyMemory<byte> Body,
    IReadOnlyDictionary<string, string>? Headers = null);
