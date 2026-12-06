using System.Threading.Channels;
using Cails.Core.Bridge.Errors;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Platform.Abstractions.WebView;

namespace Cails.Core.Bridge.Streaming;

/// <summary>
/// Bounded-channel <see cref="IStreamDispatcher"/> converting C# <see cref="IAsyncEnumerable{T}"/> streams
/// into ordered 5-byte length-prefixed gRPC <see cref="GrpcWireKind.StreamData"/> frames and terminal <see cref="GrpcWireKind.Trailers"/>.
/// </summary>
public sealed class StreamDispatcher : IStreamDispatcher
{
    private const int BoundedCapacity = 64;
    private readonly IBridgeExceptionMapper _exceptionMapper;

    /// <summary>Initializes a new instance of the <see cref="StreamDispatcher"/> class.</summary>
    public StreamDispatcher(IBridgeExceptionMapper exceptionMapper)
    {
        _exceptionMapper = exceptionMapper ?? throw new ArgumentNullException(nameof(exceptionMapper));
    }

    /// <inheritdoc />
    public async Task DispatchAsync(
        IServiceMethodInvoker invoker,
        ReadOnlyMemory<byte> requestProto,
        CallContext context,
        IWebViewHandle webView)
    {
        var channel = Channel.CreateBounded<ReadOnlyMemory<byte>>(new BoundedChannelOptions(BoundedCapacity)
        {
            SingleWriter = true,
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait,
        });

        var ct = context.CancellationToken;
        var producer = ProduceAsync(invoker, requestProto, context, channel.Writer, ct);

        var seq = 0;
        GrpcErrorPayload? terminalError = null;
        try
        {
            await foreach (var itemProto in channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                var frame = GrpcEnvelopePayload.CreateStreamData(context.CallId, seq++, itemProto.Span);
                await webView.PostMessageJsonAsync(GrpcEnvelopeCodec.Serialize(frame), ct).ConfigureAwait(false);
            }

            await producer.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            terminalError = _exceptionMapper.Map(ex);
            try { await producer.ConfigureAwait(false); }
            catch (Exception) { }
        }

        var trailers = GrpcEnvelopePayload.CreateTrailers(context.CallId, terminalError);
        try
        {
            await webView.PostMessageJsonAsync(GrpcEnvelopeCodec.Serialize(trailers), CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // Window or dispatcher already disposed during shutdown.
        }
    }

    private static async Task ProduceAsync(
        IServiceMethodInvoker invoker,
        ReadOnlyMemory<byte> requestProto,
        CallContext context,
        ChannelWriter<ReadOnlyMemory<byte>> writer,
        CancellationToken ct)
    {
        try
        {
            await foreach (var item in invoker.InvokeStreamAsync(requestProto, context).WithCancellation(ct).ConfigureAwait(false))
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
