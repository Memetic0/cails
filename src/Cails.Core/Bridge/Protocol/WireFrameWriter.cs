using System.Buffers;
using System.Text;
using System.Text.Json;
using Cails.Core.Bridge.Protocol.Types;

namespace Cails.Core.Bridge.Protocol;

internal static class WireFrameWriter
{
    public static string Write(WireFramePayload frame)
    {
        var buffer = new ArrayBufferWriter<byte>(256);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("v", frame.Version);
            writer.WriteString("t", KindToWireName(frame.Kind));
            WriteBody(writer, frame);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteBody(Utf8JsonWriter writer, WireFramePayload frame)
    {
        switch (frame.Kind)
        {
            case WireFrameKind.Call:
                writer.WriteString("id", frame.Id);
                writer.WriteString("svc", frame.Service);
                writer.WriteString("fn", frame.Method);
                writer.WritePropertyName("args");
                WriteElementOrEmptyArray(writer, frame.Args);
                break;
            case WireFrameKind.Reply:
                writer.WriteString("id", frame.Id);
                writer.WriteBoolean("ok", true);
                writer.WritePropertyName("data");
                WriteElementOrNull(writer, frame.Data);
                break;
            case WireFrameKind.Error:
                writer.WriteString("id", frame.Id);
                writer.WriteBoolean("ok", false);
                WriteErrorProperty(writer, frame.Error!);
                break;
            case WireFrameKind.Cancel:
                writer.WriteString("id", frame.Id);
                break;
            case WireFrameKind.StreamChunk:
                writer.WriteString("id", frame.Id);
                writer.WriteNumber("seq", frame.Seq ?? 0);
                writer.WritePropertyName("data");
                WriteElementOrNull(writer, frame.Data);
                break;
            case WireFrameKind.StreamEnd:
                writer.WriteString("id", frame.Id);
                if (frame.Error is not null) { WriteErrorProperty(writer, frame.Error); }
                break;
            case WireFrameKind.Event:
                writer.WriteString("name", frame.Name);
                writer.WritePropertyName("data");
                WriteElementOrNull(writer, frame.Data);
                if (frame.Scope is not null) { writer.WriteString("scope", frame.Scope); }
                break;
        }
    }

    private static string KindToWireName(WireFrameKind kind) => kind switch
    {
        WireFrameKind.Call => "call",
        WireFrameKind.Reply => "reply",
        WireFrameKind.Error => "error",
        WireFrameKind.Cancel => "cancel",
        WireFrameKind.StreamChunk => "stream_chunk",
        WireFrameKind.StreamEnd => "stream_end",
        WireFrameKind.Event => "event",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static void WriteErrorProperty(Utf8JsonWriter writer, WireErrorPayload err)
    {
        writer.WritePropertyName("err");
        writer.WriteStartObject();
        writer.WriteString("code", err.Code);
        writer.WriteString("msg", err.Msg);
        if (err.Type is not null) { writer.WriteString("type", err.Type); }
        if (err.Details.HasValue) { writer.WritePropertyName("details"); err.Details.Value.WriteTo(writer); }
        if (err.Stack is not null) { writer.WriteString("stack", err.Stack); }
        writer.WriteEndObject();
    }

    private static void WriteElementOrNull(Utf8JsonWriter writer, JsonElement? el)
    {
        if (el.HasValue && el.Value.ValueKind != JsonValueKind.Undefined) { el.Value.WriteTo(writer); }
        else { writer.WriteNullValue(); }
    }

    private static void WriteElementOrEmptyArray(Utf8JsonWriter writer, JsonElement? el)
    {
        if (el.HasValue && el.Value.ValueKind == JsonValueKind.Array) { el.Value.WriteTo(writer); }
        else { writer.WriteStartArray(); writer.WriteEndArray(); }
    }
}
