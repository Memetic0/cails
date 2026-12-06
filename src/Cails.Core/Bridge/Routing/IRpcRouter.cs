using Cails.Core.Bridge.Protocol.Types;
using Cails.Platform.Abstractions.WebView;

namespace Cails.Core.Bridge.Routing;

/// <summary>
/// Routes validated inbound binary gRPC bridge envelopes to DI-scoped service invokers and cancellation trackers.
/// </summary>
public interface IRpcRouter
{
    /// <summary>Handles a single inbound binary gRPC envelope from <paramref name="webView"/>.</summary>
    Task HandleFrameAsync(
        GrpcEnvelopePayload frame,
        string windowId,
        Uri origin,
        IWebViewHandle webView,
        CancellationToken hostToken = default);
}
