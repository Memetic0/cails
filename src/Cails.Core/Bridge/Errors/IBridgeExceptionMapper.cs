using Cails.Core.Bridge.Protocol.Types;

namespace Cails.Core.Bridge.Errors;

/// <summary>
/// Maps .NET exceptions into canonical gRPC status codes and structured <see cref="GrpcErrorPayload"/> trailers.
/// </summary>
public interface IBridgeExceptionMapper
{
    /// <summary>Converts an exception into a safe, wire-serializable <see cref="GrpcErrorPayload"/>.</summary>
    /// <param name="exception">The exception thrown during gRPC invocation.</param>
    GrpcErrorPayload Map(Exception exception);
}
