using Cails.Core.Bridge.Protocol.Types;

namespace Cails.Core.Bridge.Protocol;

/// <summary>
/// Reflection-free, NativeAOT-compatible JSON encoder and decoder facade for Wire Protocol v1 frames.
/// </summary>
public static class WireFrameCodec
{
    /// <summary>
    /// Serializes a <see cref="WireFramePayload"/> into a compact UTF-8 JSON string without reflection.
    /// </summary>
    /// <param name="frame">The frame to encode.</param>
    public static string Serialize(WireFramePayload frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return WireFrameWriter.Write(frame);
    }

    /// <summary>
    /// Parses a UTF-8 JSON string into a validated <see cref="WireFramePayload"/> without reflection.
    /// </summary>
    /// <param name="json">Raw JSON payload.</param>
    /// <exception cref="FormatException">Thrown when the frame violates Wire Protocol v1 invariants.</exception>
    public static WireFramePayload Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return WireFrameReader.Read(json);
    }
}
