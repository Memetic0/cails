namespace Cails.Platform.Abstractions.WebView.Types;

/// <summary>
/// Event payload raised when the WebView requests a resource matching the application's custom URI scheme.
/// </summary>
public sealed class WebViewAssetRequestedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebViewAssetRequestedEventArgs"/> class.
    /// </summary>
    /// <param name="windowId">Identifier of the owning window.</param>
    /// <param name="request">Intercepted asset request.</param>
    public WebViewAssetRequestedEventArgs(string windowId, WebViewAssetRequest request)
    {
        WindowId = windowId ?? throw new ArgumentNullException(nameof(windowId));
        Request = request ?? throw new ArgumentNullException(nameof(request));
    }

    /// <summary>
    /// Gets the identifier of the owning window.
    /// </summary>
    public string WindowId { get; }

    /// <summary>
    /// Gets the intercepted asset request details.
    /// </summary>
    public WebViewAssetRequest Request { get; }

    /// <summary>
    /// Gets or sets the synchronous in-memory response, if handled synchronously.
    /// </summary>
    public WebViewAssetResponse? Response { get; set; }

    /// <summary>
    /// Gets or sets an asynchronous response provider callback for deferred asset resolution.
    /// </summary>
    public Func<CancellationToken, ValueTask<WebViewAssetResponse>>? ResponseProvider { get; set; }
}
