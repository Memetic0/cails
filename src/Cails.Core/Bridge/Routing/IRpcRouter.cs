using Cails.Core.Bridge.Protocol.Types;
using Cails.Platform.Abstractions.WebView;

namespace Cails.Core.Bridge.Routing;

/// <summary>
/// Routes incoming Wire Protocol v1 RPC <c>call</c> and <c>cancel</c> frames to registered service invokers.
/// </summary>
public interface IRpcRouter
{
    /// <summary>
    /// Handles a validated incoming RPC or cancel frame asynchronously on the thread pool.
    /// </summary>
    /// <param name="frame">Parsed Wire Protocol v1 frame.</param>
    /// <param name="windowId">Identifier of the calling window.</param>
    /// <param name="origin">Verified caller origin URI.</param>
    /// <param name="webView">Target WebView for reply/stream frames.</param>
    /// <param name="hostToken">Host shutdown cancellation token.</param>
    Task HandleFrameAsync(
        WireFramePayload frame,
        string windowId,
        Uri origin,
        IWebViewHandle webView,
        CancellationToken hostToken = default);
}
