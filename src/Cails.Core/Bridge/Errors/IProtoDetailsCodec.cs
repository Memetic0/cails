namespace Cails.Core.Bridge.Errors;

/// <summary>
/// AOT-safe encoder converting structured <c>CailsException.Details</c> objects into binary Protobuf bytes.
/// </summary>
public interface IProtoDetailsCodec
{
    /// <summary>
    /// Attempts to encode <paramref name="details"/> into a binary Protobuf payload.
    /// </summary>
    /// <param name="details">Structured error detail object.</param>
    /// <param name="protoBytes">Encoded Protobuf payload when recognized.</param>
    bool TryEncodeDetails(object details, out byte[] protoBytes);
}
