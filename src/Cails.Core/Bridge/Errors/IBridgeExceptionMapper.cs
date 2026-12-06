using Cails.Core.Bridge.Protocol.Types;

namespace Cails.Core.Bridge.Errors;

/// <summary>
/// Maps .NET exceptions thrown by service methods into structured Wire Protocol v1 <see cref="WireErrorPayload"/> objects.
/// </summary>
public interface IBridgeExceptionMapper
{
    /// <summary>Maps an exception into a safe, serializable <see cref="WireErrorPayload"/>.</summary>
    /// <param name="exception">The thrown exception.</param>
    WireErrorPayload Map(Exception exception);
}
