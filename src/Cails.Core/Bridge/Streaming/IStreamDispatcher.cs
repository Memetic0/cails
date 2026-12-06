using System.Text.Json;
using Cails.Core.Bridge.Invocation;
using Cails.Platform.Abstractions.WebView;

namespace Cails.Core.Bridge.Streaming;

/// <summary>
/// Pumps an <see cref="IAsyncEnumerable{T}"/> stream into ordered Wire Protocol v1 frames with backpressure.
/// </summary>
public interface IStreamDispatcher
{
    /// <summary>
    /// Streams all elements from <paramref name="invoker"/> to <paramref name="webView"/> and sends terminal <c>stream_end</c>.
    /// </summary>
    /// <param name="invoker">Streaming service method invoker.</param>
    /// <param name="args">Positional argument JSON array.</param>
    /// <param name="context">Per-call execution context.</param>
    /// <param name="webView">Target WebView receiving frames.</param>
    Task DispatchAsync(
        IServiceMethodInvoker invoker,
        JsonElement args,
        CallContext context,
        IWebViewHandle webView);
}
