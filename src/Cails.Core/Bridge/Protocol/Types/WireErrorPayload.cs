using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cails.Core.Bridge.Protocol.Types;

/// <summary>
/// Structured wire error payload serialized inside <c>"error"</c> and terminal <c>"stream_end"</c> frames.
/// </summary>
/// <param name="Code">Machine-readable error code (e.g., <c>CANCELLED</c>, <c>INTERNAL_ERROR</c>).</param>
/// <param name="Msg">Human-readable error description.</param>
/// <param name="Type">Optional exception type name.</param>
/// <param name="Details">Optional structured details JSON element.</param>
/// <param name="Stack">Optional stack trace populated only in development/debug diagnostics mode.</param>
public sealed record WireErrorPayload(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("msg")] string Msg,
    [property: JsonPropertyName("type")] string? Type = null,
    [property: JsonPropertyName("details")] JsonElement? Details = null,
    [property: JsonPropertyName("stack")] string? Stack = null);
