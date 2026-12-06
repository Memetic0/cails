using System.Text.Json;

namespace Cails.Core.Bridge.Invocation;

/// <summary>
/// AOT-safe contract representing a single compiled or registered service method invoker.
/// </summary>
public interface IServiceMethodInvoker
{
    /// <summary>Gets the exposed service name.</summary>
    string ServiceName { get; }

    /// <summary>Gets the exposed method name.</summary>
    string MethodName { get; }

    /// <summary>Gets a value indicating whether this method produces an <see cref="IAsyncEnumerable{T}"/> stream.</summary>
    bool IsStreaming { get; }

    /// <summary>Invokes a unary RPC method and returns its JSON-serialized result.</summary>
    /// <param name="args">JSON array of positional arguments.</param>
    /// <param name="context">Per-call execution context.</param>
    ValueTask<JsonElement> InvokeAsync(JsonElement args, CallContext context);

    /// <summary>Invokes a streaming RPC method yielding JSON-serialized sequence items.</summary>
    /// <param name="args">JSON array of positional arguments.</param>
    /// <param name="context">Per-call execution context.</param>
    IAsyncEnumerable<JsonElement> InvokeStreamAsync(JsonElement args, CallContext context);
}
