using System.Text.Json;
using System.Threading.Channels;
using Cails.Core.Bridge.Errors;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Platform.Abstractions.WebView;

namespace Cails.Core.Bridge.Streaming;

/// <summary>
/// Bounded-channel <see cref="IStreamDispatcher"/> converting C# <see cref="IAsyncEnumerable{T}"/> streams
/// into ordered <c>stream_chunk</c> frames and terminal <c>stream_end</c>.
/// </summary>
public sealed class StreamDispatcher : IStreamDispatcher
{
    private const int BoundedCapacity = 64;
    private readonly IBridgeExceptionMapper _exceptionMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="StreamDispatcher"/> class.
    /// </summary>
    /// <param name="exceptionMapper">Exception-to-wire-error mapper.</param>
    public StreamDispatcher(IBridgeExceptionMapper exceptionMapper)
    {
        _exceptionMapper = exceptionMapper ?? throw new ArgumentNullException(nameof(exceptionMapper));
    }

    /// <inheritdoc />
    public async Task DispatchAsync(
        IServiceMethodInvoker invoker,
        JsonElement args,
        CallContext context,
        IWebViewHandle webView)
    {
        var channel = Channel.CreateBounded<JsonElement>(new BoundedChannelOptions(BoundedCapacity)
        {
            SingleWriter = true,
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait,
        });

        var ct = context.CancellationToken;
        var producer = ProduceAsync(invoker, args, context, channel.Writer, ct);

        long seq = 0;
        WireErrorPayload? terminalError = null;
        try
        {
            await foreach (var item in channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                var frame = WireFramePayload.CreateStreamChunk(context.CallId, seq++, item);
                await webView.PostMessageJsonAsync(WireFrameCodec.Serialize(frame), ct).ConfigureAwait(false);
            }

            await producer.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            terminalError = _exceptionMapper.Map(ex);
            try { await producer.ConfigureAwait(false); }
            catch (Exception) { }
        }

        var endFrame = WireFramePayload.CreateStreamEnd(context.CallId, terminalError);
        try
        {
            await webView.PostMessageJsonAsync(WireFrameCodec.Serialize(endFrame), CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Window or dispatcher already disposed during shutdown.
        }
    }

    private static async Task ProduceAsync(
        IServiceMethodInvoker invoker,
        JsonElement args,
        CallContext context,
        ChannelWriter<JsonElement> writer,
        CancellationToken ct)
    {
        try
        {
            await foreach (var item in invoker.InvokeStreamAsync(args, context).WithCancellation(ct).ConfigureAwait(false))
            {
                await writer.WriteAsync(item, ct).ConfigureAwait(false);
            }

            writer.TryComplete();
        }
        catch (Exception ex)
        {
            writer.TryComplete(ex);
        }
    }
}
