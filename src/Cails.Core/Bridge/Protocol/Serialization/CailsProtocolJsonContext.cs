using System.Text.Json;
using System.Text.Json.Serialization;
using Cails.Core.Bridge.Protocol.Types;

namespace Cails.Core.Bridge.Protocol.Serialization;

/// <summary>
/// Source-generated AOT-safe JSON serializer context for Wire Protocol v1 primitives and error envelopes.
/// </summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(WireErrorPayload))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
public sealed partial class CailsProtocolJsonContext : JsonSerializerContext
{
}
