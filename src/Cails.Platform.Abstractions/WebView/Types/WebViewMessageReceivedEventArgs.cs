namespace Cails.Platform.Abstractions.WebView.Types;

/// <summary>
/// Event payload raised when JavaScript posts a message over the native in-memory WebView bridge.
/// </summary>
public sealed class WebViewMessageReceivedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebViewMessageReceivedEventArgs"/> class.
    /// </summary>
    /// <param name="windowId">Identifier of the window owning the WebView.</param>
    /// <param name="sourceOrigin">Origin URI of the frame that posted the message.</param>
    /// <param name="messageJson">Raw UTF-8 JSON message payload.</param>
    public WebViewMessageReceivedEventArgs(string windowId, Uri sourceOrigin, string messageJson)
    {
        WindowId = windowId ?? throw new ArgumentNullException(nameof(windowId));
        SourceOrigin = sourceOrigin ?? throw new ArgumentNullException(nameof(sourceOrigin));
        MessageJson = messageJson ?? throw new ArgumentNullException(nameof(messageJson));
    }

    /// <summary>
    /// Gets the identifier of the window that received the message.
    /// </summary>
    public string WindowId { get; }

    /// <summary>
    /// Gets the origin URI of the JavaScript context that sent the message.
    /// </summary>
    public Uri SourceOrigin { get; }

    /// <summary>
    /// Gets the raw JSON payload posted by JavaScript.
    /// </summary>
    public string MessageJson { get; }
}
