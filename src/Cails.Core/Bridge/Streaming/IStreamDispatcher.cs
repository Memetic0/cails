using Cails.Core.Bridge.Invocation;
using Cails.Platform.Abstractions.WebView;

namespace Cails.Core.Bridge.Streaming;

/// <summary>
/// Dispatches server-streaming binary Protobuf gRPC responses with bounded backpressure.
/// </summary>
public interface IStreamDispatcher
{
    /// <summary>Streams ordered 5-byte gRPC data frames and a terminal trailers frame to <paramref name="webView"/>.</summary>
    Task DispatchAsync(
        IServiceMethodInvoker invoker,
        ReadOnlyMemory<byte> requestProto,
        CallContext context,
        IWebViewHandle webView);
}
