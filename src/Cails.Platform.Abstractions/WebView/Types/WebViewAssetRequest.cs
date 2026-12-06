namespace Cails.Platform.Abstractions.WebView.Types;

/// <summary>
/// Represents an in-memory HTTP-like asset request intercepted from a custom WebView URI scheme.
/// </summary>
/// <param name="Method">HTTP verb such as GET or HEAD.</param>
/// <param name="Uri">Requested URI (e.g., <c>cails://app/index.html</c>).</param>
/// <param name="Headers">Case-insensitive request headers supplied by the WebView.</param>
public sealed record WebViewAssetRequest(
    string Method,
    Uri Uri,
    IReadOnlyDictionary<string, string> Headers);
