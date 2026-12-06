using Cails.Platform.Abstractions.WebView.Types;

namespace Cails.Assets.Pipeline.Types;

/// <summary>
/// Immutable in-memory asset request routed through <see cref="IAssetPipeline"/>.
/// </summary>
/// <param name="Method">HTTP verb (e.g., GET or HEAD).</param>
/// <param name="Uri">Target custom-scheme URI.</param>
/// <param name="Headers">Request headers.</param>
public readonly record struct AssetRequest(
    string Method,
    Uri Uri,
    IReadOnlyDictionary<string, string> Headers)
{
    /// <summary>
    /// Performs a case-insensitive header lookup on <see cref="Headers"/>.
    /// </summary>
    /// <param name="name">Header name.</param>
    /// <param name="value">Matching header value when found.</param>
    public bool TryGetHeader(string name, out string? value)
    {
        if (Headers is not null)
        {
            if (Headers.TryGetValue(name, out value))
            {
                return true;
            }

            foreach (var kvp in Headers)
            {
                if (string.Equals(kvp.Key, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = kvp.Value;
                    return true;
                }
            }
        }

        value = null;
        return false;
    }

    /// <summary>
    /// Adapts a platform <see cref="WebViewAssetRequest"/> into an <see cref="AssetRequest"/>.
    /// </summary>
    /// <param name="request">Platform WebView asset request.</param>
    public static AssetRequest FromWebViewRequest(WebViewAssetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new AssetRequest(request.Method, request.Uri, request.Headers);
    }
}
