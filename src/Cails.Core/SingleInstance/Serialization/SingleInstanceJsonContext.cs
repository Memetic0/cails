using System.Text.Json.Serialization;
using Cails.Core.SingleInstance.Types;

namespace Cails.Core.SingleInstance.Serialization;

[JsonSerializable(typeof(SingleInstancePayload))]
internal sealed partial class SingleInstanceJsonContext : JsonSerializerContext
{
}
