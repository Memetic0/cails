using System.Text;
using Cails.Platform.Abstractions.WebView.Types;

namespace Cails.Assets.Pipeline.Types;

/// <summary>
/// Immutable in-memory asset response returned by <see cref="IAssetPipeline"/>.
/// </summary>
/// <param name="StatusCode">HTTP status code.</param>
/// <param name="ContentType">MIME content type.</param>
/// <param name="Body">Response payload bytes.</param>
/// <param name="Headers">Additional response headers (ETag, Content-Range, CSP, etc.).</param>
public readonly record struct AssetResponse(
    int StatusCode,
    string ContentType,
    ReadOnlyMemory<byte> Body,
    IReadOnlyDictionary<string, string> Headers)
{
    private static readonly IReadOnlyDictionary<string, string> EmptyHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a plain-text status response (e.g., 403, 404, 416).</summary>
    public static AssetResponse Status(int statusCode, string message, IReadOnlyDictionary<string, string>? headers = null)
        => new(statusCode, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(message), headers ?? EmptyHeaders);

    /// <summary>Converts this response to a platform <see cref="WebViewAssetResponse"/>.</summary>
    public WebViewAssetResponse ToWebViewResponse()
        => new(StatusCode, ContentType, Body, Headers);
}
