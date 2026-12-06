namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// AOT-safe delegate-backed <see cref="IServiceMethodInvoker"/> for unary and server-streaming binary Protobuf gRPC handlers.
/// </summary>
public sealed class DelegateServiceMethodInvoker : IServiceMethodInvoker
{
    private readonly Func<ReadOnlyMemory<byte>, CallContext, ValueTask<ReadOnlyMemory<byte>>>? _unary;
    private readonly Func<ReadOnlyMemory<byte>, CallContext, IAsyncEnumerable<ReadOnlyMemory<byte>>>? _stream;

    private DelegateServiceMethodInvoker(
        string serviceName,
        string methodName,
        Func<ReadOnlyMemory<byte>, CallContext, ValueTask<ReadOnlyMemory<byte>>>? unary,
        Func<ReadOnlyMemory<byte>, CallContext, IAsyncEnumerable<ReadOnlyMemory<byte>>>? stream)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
        ServiceName = serviceName;
        MethodName = methodName;
        GrpcPath = $"/{serviceName}/{methodName}";
        _unary = unary;
        _stream = stream;
    }

    /// <summary>Creates a unary binary Protobuf gRPC invoker.</summary>
    public static DelegateServiceMethodInvoker CreateUnary(
        string serviceName,
        string methodName,
        Func<ReadOnlyMemory<byte>, CallContext, ValueTask<ReadOnlyMemory<byte>>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return new DelegateServiceMethodInvoker(serviceName, methodName, handler, null);
    }

    /// <summary>Creates a server-streaming binary Protobuf gRPC invoker.</summary>
    public static DelegateServiceMethodInvoker CreateStream(
        string serviceName,
        string methodName,
        Func<ReadOnlyMemory<byte>, CallContext, IAsyncEnumerable<ReadOnlyMemory<byte>>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return new DelegateServiceMethodInvoker(serviceName, methodName, null, handler);
    }

    /// <inheritdoc />
    public string ServiceName { get; }

    /// <inheritdoc />
    public string MethodName { get; }

    /// <inheritdoc />
    public string GrpcPath { get; }

    /// <inheritdoc />
    public bool IsStreaming => _stream is not null;

    /// <inheritdoc />
    public ValueTask<ReadOnlyMemory<byte>> InvokeAsync(ReadOnlyMemory<byte> requestProto, CallContext context)
        => _unary is not null
            ? _unary(requestProto, context)
            : throw new InvalidOperationException($"Method '{GrpcPath}' is server-streaming; call InvokeStreamAsync.");

    /// <inheritdoc />
    public IAsyncEnumerable<ReadOnlyMemory<byte>> InvokeStreamAsync(ReadOnlyMemory<byte> requestProto, CallContext context)
        => _stream is not null
            ? _stream(requestProto, context)
            : throw new InvalidOperationException($"Method '{GrpcPath}' is unary; call InvokeAsync.");
}
