using System.Text.Json;

namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// AOT-safe delegate-backed <see cref="IServiceMethodInvoker"/> for unary and streaming RPC handlers.
/// </summary>
public sealed class DelegateServiceMethodInvoker : IServiceMethodInvoker
{
    private readonly Func<JsonElement, CallContext, ValueTask<JsonElement>>? _unary;
    private readonly Func<JsonElement, CallContext, IAsyncEnumerable<JsonElement>>? _stream;

    private DelegateServiceMethodInvoker(
        string serviceName,
        string methodName,
        Func<JsonElement, CallContext, ValueTask<JsonElement>>? unary,
        Func<JsonElement, CallContext, IAsyncEnumerable<JsonElement>>? stream)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
        ServiceName = serviceName;
        MethodName = methodName;
        _unary = unary;
        _stream = stream;
    }

    /// <summary>Creates a unary RPC invoker.</summary>
    public static DelegateServiceMethodInvoker CreateUnary(
        string serviceName,
        string methodName,
        Func<JsonElement, CallContext, ValueTask<JsonElement>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return new DelegateServiceMethodInvoker(serviceName, methodName, handler, null);
    }

    /// <summary>Creates a streaming RPC invoker.</summary>
    public static DelegateServiceMethodInvoker CreateStream(
        string serviceName,
        string methodName,
        Func<JsonElement, CallContext, IAsyncEnumerable<JsonElement>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return new DelegateServiceMethodInvoker(serviceName, methodName, null, handler);
    }

    /// <inheritdoc />
    public string ServiceName { get; }

    /// <inheritdoc />
    public string MethodName { get; }

    /// <inheritdoc />
    public bool IsStreaming => _stream is not null;

    /// <inheritdoc />
    public ValueTask<JsonElement> InvokeAsync(JsonElement args, CallContext context)
        => _unary is not null
            ? _unary(args, context)
            : throw new InvalidOperationException($"Method '{ServiceName}.{MethodName}' is streaming; call InvokeStreamAsync.");

    /// <inheritdoc />
    public IAsyncEnumerable<JsonElement> InvokeStreamAsync(JsonElement args, CallContext context)
        => _stream is not null
            ? _stream(args, context)
            : throw new InvalidOperationException($"Method '{ServiceName}.{MethodName}' is unary; call InvokeAsync.");
}
