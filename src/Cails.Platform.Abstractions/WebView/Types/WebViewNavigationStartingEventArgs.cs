namespace Cails.Platform.Abstractions.WebView.Types;

/// <summary>
/// Cancellable event payload raised before the WebView navigates to a target URI.
/// </summary>
public sealed class WebViewNavigationStartingEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebViewNavigationStartingEventArgs"/> class.
    /// </summary>
    /// <param name="windowId">Identifier of the owning window.</param>
    /// <param name="targetUri">Target navigation URI.</param>
    /// <param name="isMainFrame">Whether the navigation targets the top-level document.</param>
    public WebViewNavigationStartingEventArgs(string windowId, Uri targetUri, bool isMainFrame)
    {
        WindowId = windowId ?? throw new ArgumentNullException(nameof(windowId));
        TargetUri = targetUri ?? throw new ArgumentNullException(nameof(targetUri));
        IsMainFrame = isMainFrame;
    }

    /// <summary>
    /// Gets the identifier of the owning window.
    /// </summary>
    public string WindowId { get; }

    /// <summary>
    /// Gets the URI to which the WebView is navigating.
    /// </summary>
    public Uri TargetUri { get; }

    /// <summary>
    /// Gets a value indicating whether the navigation occurs in the main document frame.
    /// </summary>
    public bool IsMainFrame { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the navigation should be blocked.
    /// </summary>
    public bool Cancel { get; set; }
}
