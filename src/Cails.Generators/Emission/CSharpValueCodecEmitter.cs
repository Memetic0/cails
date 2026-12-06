using System.Text;
using Cails.Generators.Models;

namespace Cails.Generators.Emission;

internal static class CSharpValueCodecEmitter
{
    public static void AppendDeserializeAssignment(StringBuilder sb, string varName, string elExpr, TypeUsageModel type, string indent)
    {
        if (type.IsNullable)
        {
            sb.Append(indent).Append("if (").Append(elExpr).Append(".ValueKind == global::System.Text.Json.JsonValueKind.Null) { ")
              .Append(varName).Append(" = default; }\n");
            sb.Append(indent).Append("else { ").Append(varName).Append(" = ")
              .Append(BuildNonNullDeserializeExpr(elExpr, type)).Append("; }\n");
            return;
        }

        sb.Append(indent).Append(varName).Append(" = ").Append(BuildNonNullDeserializeExpr(elExpr, type)).Append(";\n");
    }

    public static string BuildSerializeExpr(string varExpr, TypeUsageModel type)
    {
        if (type.IsInt64AsString)
        {
            return type.IsNullable
                ? $"{varExpr} is null ? default : global::System.Text.Json.JsonSerializer.SerializeToElement({varExpr}.Value.ToString(global::System.Globalization.CultureInfo.InvariantCulture), CailsGeneratedJsonContext.Default.Type_System_String)"
                : $"global::System.Text.Json.JsonSerializer.SerializeToElement({varExpr}.ToString(global::System.Globalization.CultureInfo.InvariantCulture), CailsGeneratedJsonContext.Default.Type_System_String)";
        }

        if (type.IsReadOnlyMemoryByte)
        {
            return type.IsNullable
                ? $"{varExpr} is null ? default : global::System.Text.Json.JsonSerializer.SerializeToElement({varExpr}.Value.ToArray(), CailsGeneratedJsonContext.Default.Type_ByteArray)"
                : $"global::System.Text.Json.JsonSerializer.SerializeToElement({varExpr}.ToArray(), CailsGeneratedJsonContext.Default.Type_ByteArray)";
        }

        if (type.IsPolymorphicUnion)
        {
            return type.IsNullable
                ? $"{varExpr} is null ? default : CailsGeneratedJsonContext.SerializePoly({varExpr}, CailsGeneratedJsonContext.Default.Poly_{type.JsonTypePropertyName})"
                : $"CailsGeneratedJsonContext.SerializePoly({varExpr}, CailsGeneratedJsonContext.Default.Poly_{type.JsonTypePropertyName})";
        }

        if (type.IsNullable)
        {
            var inner = IsPrimitiveValueType(type.StjTargetType) ? $"{varExpr}.Value" : varExpr;
            return $"{varExpr} is null ? default : global::System.Text.Json.JsonSerializer.SerializeToElement({inner}, CailsGeneratedJsonContext.Default.{type.JsonTypePropertyName})";
        }

        return $"global::System.Text.Json.JsonSerializer.SerializeToElement({varExpr}, CailsGeneratedJsonContext.Default.{type.JsonTypePropertyName})";
    }

    private static string BuildNonNullDeserializeExpr(string elExpr, TypeUsageModel type)
    {
        if (type.IsInt64AsString)
        {
            return $"{elExpr}.ValueKind == global::System.Text.Json.JsonValueKind.String ? {type.StjTargetType}.Parse({elExpr}.GetString()!, global::System.Globalization.CultureInfo.InvariantCulture) : global::System.Text.Json.JsonSerializer.Deserialize({elExpr}, CailsGeneratedJsonContext.Default.{type.JsonTypePropertyName})";
        }

        if (type.IsReadOnlyMemoryByte)
        {
            return $"new global::System.ReadOnlyMemory<byte>(global::System.Text.Json.JsonSerializer.Deserialize({elExpr}, CailsGeneratedJsonContext.Default.Type_ByteArray) ?? global::System.Array.Empty<byte>())";
        }

        if (type.IsPolymorphicUnion)
        {
            return $"CailsGeneratedJsonContext.DeserializePoly({elExpr}, CailsGeneratedJsonContext.Default.Poly_{type.JsonTypePropertyName})";
        }

        return $"global::System.Text.Json.JsonSerializer.Deserialize({elExpr}, CailsGeneratedJsonContext.Default.{type.JsonTypePropertyName})!";
    }

    private static bool IsPrimitiveValueType(string stjType)
        => stjType is "global::System.Boolean" or "global::System.Byte" or "global::System.SByte"
            or "global::System.Int16" or "global::System.UInt16" or "global::System.Int32" or "global::System.UInt32"
            or "global::System.Int64" or "global::System.UInt64" or "global::System.Single" or "global::System.Double"
            or "global::System.Decimal" or "global::System.Char" or "global::System.DateTime" or "global::System.DateTimeOffset"
            or "global::System.DateOnly" or "global::System.TimeOnly" or "global::System.TimeSpan" or "global::System.Guid"
            or "global::System.Int128" or "global::System.UInt128";
}
