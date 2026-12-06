namespace Cails.Core.Bridge.Protocol.Types;

/// <summary>
/// Discriminates the 7 Wire Protocol v1 frame types exchanged over the in-memory C# ↔ JS bridge.
/// </summary>
public enum WireFrameKind
{
    /// <summary>JS to C# RPC invocation request (<c>"call"</c>).</summary>
    Call = 0,

    /// <summary>C# to JS successful RPC reply (<c>"reply"</c>).</summary>
    Reply = 1,

    /// <summary>C# to JS structured RPC error (<c>"error"</c>).</summary>
    Error = 2,

    /// <summary>JS to C# in-flight cancellation request (<c>"cancel"</c>).</summary>
    Cancel = 3,

    /// <summary>C# to JS ordered item emitted from an async stream (<c>"stream_chunk"</c>).</summary>
    StreamChunk = 4,

    /// <summary>C# to JS terminal async stream frame (<c>"stream_end"</c>).</summary>
    StreamEnd = 5,

    /// <summary>Bidirectional pub/sub event frame (<c>"event"</c>).</summary>
    Event = 6,
}
