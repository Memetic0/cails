using Cails.Platform.Abstractions.WebView.Types;

namespace Cails.Platform.Abstractions.WebView;

/// <summary>
/// Handle to an OS-native WebView control hosted within a desktop window.
/// </summary>
public interface IWebViewHandle
{
    /// <summary>
    /// Gets the current top-level URI loaded in the WebView, if any.
    /// </summary>
    Uri? CurrentUri { get; }

    /// <summary>
    /// Gets a value indicating whether developer tools are enabled for this WebView.
    /// </summary>
    bool IsDevToolsEnabled { get; }

    /// <summary>
    /// Raised when JavaScript posts a message to the host over the in-memory bridge.
    /// </summary>
    event EventHandler<WebViewMessageReceivedEventArgs>? MessageReceived;

    /// <summary>
    /// Raised when the WebView intercepts an in-memory custom scheme asset request.
    /// </summary>
    event EventHandler<WebViewAssetRequestedEventArgs>? AssetRequestReceived;

    /// <summary>
    /// Raised before a WebView navigation begins, allowing security policies to block untrusted destinations.
    /// </summary>
    event EventHandler<WebViewNavigationStartingEventArgs>? NavigationStarting;

    /// <summary>
    /// Navigates the WebView to the specified URI (either custom scheme or dev server URL).
    /// </summary>
    /// <param name="uri">The target URI.</param>
    void Navigate(Uri uri);

    /// <summary>
    /// Reloads the current WebView document.
    /// </summary>
    void Reload();

    /// <summary>
    /// Registers a JavaScript snippet executed at document start before page scripts run.
    /// </summary>
    /// <param name="script">JavaScript source text to inject.</param>
    void AddDocumentStartScript(string script);

    /// <summary>
    /// Sends a JSON message asynchronously from C# to JavaScript over the in-memory bridge.
    /// </summary>
    /// <param name="json">UTF-8 JSON payload.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask PostMessageJsonAsync(string json, CancellationToken ct = default);

    /// <summary>
    /// Evaluates JavaScript in the WebView context and returns its JSON-encoded result when available.
    /// </summary>
    /// <param name="script">JavaScript expression or statements to evaluate.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<string?> EvaluateJavaScriptAsync(string script, CancellationToken ct = default);

    /// <summary>
    /// Opens the WebView developer tools inspector when <see cref="IsDevToolsEnabled"/> is <see langword="true"/>.
    /// </summary>
    void OpenDevTools();
}
