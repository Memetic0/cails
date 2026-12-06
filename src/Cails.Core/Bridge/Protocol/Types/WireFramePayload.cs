using System.Text.Json;

namespace Cails.Core.Bridge.Protocol.Types;

/// <summary>
/// Immutable representation of a Wire Protocol v1 frame exchanged between JavaScript and C#.
/// </summary>
/// <param name="Version">Protocol version (must equal <c>1</c>).</param>
/// <param name="Kind">Frame kind discriminator.</param>
/// <param name="Id">Correlation identifier for RPC/stream/cancel frames.</param>
/// <param name="Service">Target C# service name for <see cref="WireFrameKind.Call"/>.</param>
/// <param name="Method">Target C# method name for <see cref="WireFrameKind.Call"/>.</param>
/// <param name="Args">JSON array of positional arguments for <see cref="WireFrameKind.Call"/>.</param>
/// <param name="Ok">Boolean success discriminator for reply/error frames.</param>
/// <param name="Data">JSON payload for reply, stream chunk, or event frames.</param>
/// <param name="Error">Structured error payload for error or failed stream-end frames.</param>
/// <param name="Seq">Zero-based monotonic sequence index for <see cref="WireFrameKind.StreamChunk"/>.</param>
/// <param name="Name">Event name for <see cref="WireFrameKind.Event"/>.</param>
/// <param name="Scope">Optional event target scope (e.g., window ID).</param>
public sealed record WireFramePayload(
    int Version,
    WireFrameKind Kind,
    string? Id = null,
    string? Service = null,
    string? Method = null,
    JsonElement? Args = null,
    bool? Ok = null,
    JsonElement? Data = null,
    WireErrorPayload? Error = null,
    long? Seq = null,
    string? Name = null,
    string? Scope = null)
{
    /// <summary>Gets the supported Wire Protocol version (<c>1</c>).</summary>
    public const int CurrentVersion = 1;

    /// <summary>Creates a <c>"call"</c> frame.</summary>
    public static WireFramePayload CreateCall(string id, string service, string method, JsonElement args)
        => new(CurrentVersion, WireFrameKind.Call, Id: id, Service: service, Method: method, Args: args);

    /// <summary>Creates a <c>"reply"</c> frame.</summary>
    public static WireFramePayload CreateReply(string id, JsonElement data)
        => new(CurrentVersion, WireFrameKind.Reply, Id: id, Ok: true, Data: data);

    /// <summary>Creates an <c>"error"</c> frame.</summary>
    public static WireFramePayload CreateError(string id, WireErrorPayload error)
        => new(CurrentVersion, WireFrameKind.Error, Id: id, Ok: false, Error: error);

    /// <summary>Creates a <c>"cancel"</c> frame.</summary>
    public static WireFramePayload CreateCancel(string id)
        => new(CurrentVersion, WireFrameKind.Cancel, Id: id);

    /// <summary>Creates a <c>"stream_chunk"</c> frame.</summary>
    public static WireFramePayload CreateStreamChunk(string id, long seq, JsonElement data)
        => new(CurrentVersion, WireFrameKind.StreamChunk, Id: id, Seq: seq, Data: data);

    /// <summary>Creates a <c>"stream_end"</c> frame.</summary>
    public static WireFramePayload CreateStreamEnd(string id, WireErrorPayload? error = null)
        => new(CurrentVersion, WireFrameKind.StreamEnd, Id: id, Error: error);

    /// <summary>Creates an <c>"event"</c> frame.</summary>
    public static WireFramePayload CreateEvent(string name, JsonElement data, string? scope = null)
        => new(CurrentVersion, WireFrameKind.Event, Name: name, Data: data, Scope: scope);
}
