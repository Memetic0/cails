using System.Text.Json;
using Cails.Core.Bridge.Protocol.Types;

namespace Cails.Core.Bridge.Protocol;

internal static class WireFrameReader
{
    public static WireFramePayload Read(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Wire frame must be a JSON object.");
        }

        if (!root.TryGetProperty("v", out var vProp)
            || vProp.ValueKind != JsonValueKind.Number
            || vProp.GetInt32() != WireFramePayload.CurrentVersion)
        {
            throw new FormatException("Unsupported or missing wire protocol version.");
        }

        if (!root.TryGetProperty("t", out var tProp) || tProp.ValueKind != JsonValueKind.String)
        {
            throw new FormatException("Missing wire frame type discriminator 't'.");
        }

        return ParseKind(tProp.GetString()) switch
        {
            WireFrameKind.Call => WireFramePayload.CreateCall(
                RequireString(root, "id"),
                RequireString(root, "svc"),
                RequireString(root, "fn"),
                root.TryGetProperty("args", out var a) && a.ValueKind == JsonValueKind.Array ? a.Clone() : EmptyArrayElement()),
            WireFrameKind.Reply => WireFramePayload.CreateReply(
                RequireString(root, "id"),
                CloneOrNull(root, "data")),
            WireFrameKind.Error => WireFramePayload.CreateError(
                RequireString(root, "id"),
                ParseError(root.GetProperty("err"))),
            WireFrameKind.Cancel => WireFramePayload.CreateCancel(RequireString(root, "id")),
            WireFrameKind.StreamChunk => WireFramePayload.CreateStreamChunk(
                RequireString(root, "id"),
                root.GetProperty("seq").GetInt64(),
                CloneOrNull(root, "data")),
            WireFrameKind.StreamEnd => WireFramePayload.CreateStreamEnd(
                RequireString(root, "id"),
                root.TryGetProperty("err", out var errProp) && errProp.ValueKind == JsonValueKind.Object ? ParseError(errProp) : null),
            WireFrameKind.Event => WireFramePayload.CreateEvent(
                RequireString(root, "name"),
                CloneOrNull(root, "data"),
                root.TryGetProperty("scope", out var sc) && sc.ValueKind == JsonValueKind.String ? sc.GetString() : null),
            _ => throw new FormatException("Unsupported wire frame kind."),
        };
    }

    private static WireFrameKind ParseKind(string? name) => name switch
    {
        "call" => WireFrameKind.Call,
        "reply" => WireFrameKind.Reply,
        "error" => WireFrameKind.Error,
        "cancel" => WireFrameKind.Cancel,
        "stream_chunk" => WireFrameKind.StreamChunk,
        "stream_end" => WireFrameKind.StreamEnd,
        "event" => WireFrameKind.Event,
        _ => throw new FormatException($"Unknown wire frame type '{name}'."),
    };

    private static string RequireString(JsonElement root, string propName)
    {
        if (!root.TryGetProperty(propName, out var prop) || prop.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Missing required string property '{propName}'.");
        }

        return prop.GetString()!;
    }

    private static JsonElement CloneOrNull(JsonElement root, string propName)
        => root.TryGetProperty(propName, out var prop) ? prop.Clone() : NullElement();

    private static WireErrorPayload ParseError(JsonElement el) => new(
        RequireString(el, "code"),
        RequireString(el, "msg"),
        el.TryGetProperty("type", out var tp) && tp.ValueKind == JsonValueKind.String ? tp.GetString() : null,
        el.TryGetProperty("details", out var dt) && dt.ValueKind != JsonValueKind.Null ? dt.Clone() : null,
        el.TryGetProperty("stack", out var st) && st.ValueKind == JsonValueKind.String ? st.GetString() : null);

    private static JsonElement NullElement() { using var d = JsonDocument.Parse("null"); return d.RootElement.Clone(); }

    private static JsonElement EmptyArrayElement() { using var d = JsonDocument.Parse("[]"); return d.RootElement.Clone(); }
}
