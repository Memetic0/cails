namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// AOT-safe contract representing a single compiled or registered binary Protobuf gRPC method invoker.
/// </summary>
public interface IServiceMethodInvoker
{
    /// <summary>Gets the exposed gRPC service name.</summary>
    string ServiceName { get; }

    /// <summary>Gets the exposed gRPC method name.</summary>
    string MethodName { get; }

    /// <summary>Gets the canonical gRPC path (<c>/Service/Method</c>).</summary>
    string GrpcPath { get; }

    /// <summary>Gets a value indicating whether this method produces a server-streaming <see cref="IAsyncEnumerable{T}"/>.</summary>
    bool IsStreaming { get; }

    /// <summary>Invokes a unary gRPC method and returns its binary Protobuf response payload.</summary>
    /// <param name="requestProto">Raw Protobuf-encoded request bytes.</param>
    /// <param name="context">Per-call execution context.</param>
    ValueTask<ReadOnlyMemory<byte>> InvokeAsync(ReadOnlyMemory<byte> requestProto, CallContext context);

    /// <summary>Invokes a server-streaming gRPC method yielding binary Protobuf item payloads.</summary>
    /// <param name="requestProto">Raw Protobuf-encoded request bytes.</param>
    /// <param name="context">Per-call execution context.</param>
    IAsyncEnumerable<ReadOnlyMemory<byte>> InvokeStreamAsync(ReadOnlyMemory<byte> requestProto, CallContext context);
}
