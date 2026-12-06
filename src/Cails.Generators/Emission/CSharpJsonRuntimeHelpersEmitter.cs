using System.Text;

namespace Cails.Generators.Emission;

internal static class CSharpJsonRuntimeHelpersEmitter
{
    public static void AppendHelpers(StringBuilder sb)
    {
        sb.Append("""

    internal static T DeserializePoly<T>(JsonElement element, JsonConverter<T> converter)
    {
        var buffer = new global::System.Buffers.ArrayBufferWriter<byte>(128);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            element.WriteTo(writer);
        }
        var reader = new Utf8JsonReader(buffer.WrittenSpan);
        reader.Read();
        return converter.Read(ref reader, typeof(T), s_defaultOptions)!;
    }

    internal static JsonElement SerializePoly<T>(T value, JsonConverter<T> converter)
    {
        var buffer = new global::System.Buffers.ArrayBufferWriter<byte>(128);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            converter.Write(writer, value, s_defaultOptions);
        }
        using var doc = JsonDocument.Parse(buffer.WrittenMemory);
        return doc.RootElement.Clone();
    }

    private sealed class CailsStringEnumConverter<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, global::System.Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, global::System.Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String && global::System.Enum.TryParse<TEnum>(reader.GetString(), ignoreCase: true, out var parsed)) { return parsed; }
            if (reader.TokenType == JsonTokenType.Number && global::System.Enum.TryParse<TEnum>(reader.GetInt64().ToString(global::System.Globalization.CultureInfo.InvariantCulture), out var num)) { return num; }
            throw new JsonException($"Invalid enum value for {typeof(TEnum).Name}.");
        }
        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
    }

    private sealed class CailsCollectionConverter<TColl, TElem>(
        global::System.Func<JsonTypeInfo<TElem>> elemInfoFactory,
        global::System.Func<List<TElem>, TColl> materialize) : JsonConverter<TColl>
        where TColl : IEnumerable<TElem>
    {
        public override TColl Read(ref Utf8JsonReader reader, global::System.Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null) { return default!; }
            if (reader.TokenType != JsonTokenType.StartArray) { throw new JsonException("Expected JSON array."); }
            var elemInfo = elemInfoFactory();
            var list = new List<TElem>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                list.Add(reader.TokenType == JsonTokenType.Null ? default! : JsonSerializer.Deserialize(ref reader, elemInfo)!);
            }
            return materialize(list);
        }

        public override void Write(Utf8JsonWriter writer, TColl value, JsonSerializerOptions options)
        {
            var elemInfo = elemInfoFactory();
            writer.WriteStartArray();
            foreach (var item in value)
            {
                if (item is null) { writer.WriteNullValue(); }
                else { JsonSerializer.Serialize(writer, item, elemInfo); }
            }
            writer.WriteEndArray();
        }
    }

    private sealed class CailsStringDictConverter<TDict, TVal>(
        global::System.Func<JsonTypeInfo<TVal>> valInfoFactory) : JsonConverter<TDict>
        where TDict : IEnumerable<KeyValuePair<string, TVal>>
    {
        public override TDict Read(ref Utf8JsonReader reader, global::System.Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null) { return default!; }
            if (reader.TokenType != JsonTokenType.StartObject) { throw new JsonException("Expected JSON object."); }
            var valInfo = valInfoFactory();
            var dict = new Dictionary<string, TVal>(global::System.StringComparer.Ordinal);
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                var key = reader.GetString()!;
                reader.Read();
                dict[key] = reader.TokenType == JsonTokenType.Null ? default! : JsonSerializer.Deserialize(ref reader, valInfo)!;
            }
            return (TDict)(object)dict;
        }

        public override void Write(Utf8JsonWriter writer, TDict value, JsonSerializerOptions options)
        {
            var valInfo = valInfoFactory();
            writer.WriteStartObject();
            foreach (var kv in value)
            {
                writer.WritePropertyName(kv.Key);
                if (kv.Value is null) { writer.WriteNullValue(); }
                else { JsonSerializer.Serialize(writer, kv.Value, valInfo); }
            }
            writer.WriteEndObject();
        }
    }
""");
    }
}
