using System.Text;
using Cails.Generators.Analysis;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;

namespace Cails.Generators.Emission;

internal static class CSharpDtoConverterEmitter
{
    public static void AppendConverter(StringBuilder sb, StjTypeDescriptorModel desc)
    {
        if (desc.Kind == StjTypeKind.Object)
        {
            AppendObjectConverter(sb, desc);
        }
        else if (desc.Kind == StjTypeKind.PolymorphicUnion)
        {
            AppendPolymorphicConverter(sb, desc);
        }
    }

    private static void AppendObjectConverter(StringBuilder sb, StjTypeDescriptorModel desc)
    {
        sb.Append("\n    private sealed class Conv_").Append(desc.PropName)
          .Append("(CailsGeneratedJsonContext ctx) : JsonConverter<").Append(desc.CSharpClosedType).Append(">\n    {\n");

        sb.Append("        public override ").Append(desc.CSharpClosedType)
          .Append(" Read(ref Utf8JsonReader reader, global::System.Type typeToConvert, JsonSerializerOptions options)\n        {\n");
        sb.Append("            if (reader.TokenType == JsonTokenType.Null) { return default!; }\n");
        sb.Append("            if (reader.TokenType != JsonTokenType.StartObject) { throw new JsonException(\"Expected JSON object.\"); }\n");

        for (var i = 0; i < desc.CtorParams.Length; i++)
        {
            var cp = desc.CtorParams[i];
            sb.Append("            ").Append(cp.CSharpType).Append(" c").Append(i).Append(" = ").Append(cp.DefaultExpr).Append(";\n");
        }

        var settable = desc.Props.Where(p => p.IsSettable && !p.MatchedByCtor).ToList();
        for (var i = 0; i < settable.Count; i++)
        {
            sb.Append("            ").Append(settable[i].CSharpType).Append(" s").Append(i).Append(" = default!; bool hs").Append(i).Append(" = false;\n");
        }

        sb.Append("            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)\n            {\n");
        sb.Append("                var prop = reader.GetString();\n");
        sb.Append("                reader.Read();\n");

        var firstBranch = true;
        for (var i = 0; i < desc.CtorParams.Length; i++)
        {
            var cp = desc.CtorParams[i];
            sb.Append(firstBranch ? "                if (" : "                else if (");
            firstBranch = false;
            sb.Append("global::System.String.Equals(prop, \"").Append(NamingConventions.EscapeStringLiteral(cp.JsonName))
              .Append("\", global::System.StringComparison.OrdinalIgnoreCase))\n");
            sb.Append("                { c").Append(i).Append(" = reader.TokenType == JsonTokenType.Null ? default! : ")
              .Append(cp.IsPolymorphic
                  ? $"ctx.Poly_{cp.TypePropName}.Read(ref reader, typeof({cp.CSharpType.TrimEnd('?')}), options)!"
                  : $"JsonSerializer.Deserialize(ref reader, ctx.{cp.TypePropName})!")
              .Append("; }\n");
        }

        for (var i = 0; i < settable.Count; i++)
        {
            var sp = settable[i];
            sb.Append(firstBranch ? "                if (" : "                else if (");
            firstBranch = false;
            sb.Append("global::System.String.Equals(prop, \"").Append(NamingConventions.EscapeStringLiteral(sp.JsonName))
              .Append("\", global::System.StringComparison.OrdinalIgnoreCase))\n");
            sb.Append("                { s").Append(i).Append(" = reader.TokenType == JsonTokenType.Null ? default! : ")
              .Append(sp.IsPolymorphic
                  ? $"ctx.Poly_{sp.TypePropName}.Read(ref reader, typeof({sp.CSharpType.TrimEnd('?')}), options)!"
                  : $"JsonSerializer.Deserialize(ref reader, ctx.{sp.TypePropName})!")
              .Append("; hs").Append(i).Append(" = true; }\n");
        }

        sb.Append(firstBranch ? "                reader.Skip();\n" : "                else { reader.Skip(); }\n");
        sb.Append("            }\n");

        var ctorArgs = string.Join(", ", Enumerable.Range(0, desc.CtorParams.Length).Select(i => $"c{i}"));
        sb.Append("            var obj = new ").Append(desc.CSharpClosedType).Append('(').Append(ctorArgs).Append(");\n");
        for (var i = 0; i < settable.Count; i++)
        {
            sb.Append("            if (hs").Append(i).Append(") { obj.").Append(settable[i].CSharpName).Append(" = s").Append(i).Append("; }\n");
        }

        sb.Append("            return obj;\n        }\n\n");

        sb.Append("        public override void Write(Utf8JsonWriter writer, ").Append(desc.CSharpClosedType)
          .Append(" value, JsonSerializerOptions options)\n        {\n");
        sb.Append("            writer.WriteStartObject();\n");
        if (!string.IsNullOrEmpty(desc.DiscriminatorProp) && !string.IsNullOrEmpty(desc.DiscriminatorTag))
        {
            sb.Append("            writer.WriteString(\"").Append(NamingConventions.EscapeStringLiteral(desc.DiscriminatorProp!))
              .Append("\", \"").Append(NamingConventions.EscapeStringLiteral(desc.DiscriminatorTag!)).Append("\");\n");
        }

        foreach (var p in desc.Props)
        {
            sb.Append("            writer.WritePropertyName(\"").Append(NamingConventions.EscapeStringLiteral(p.JsonName)).Append("\");\n");
            var writeExpr = p.IsPolymorphic
                ? $"ctx.Poly_{p.TypePropName}.Write(writer, value.{p.CSharpName}, options);"
                : $"JsonSerializer.Serialize(writer, value.{p.CSharpName}, ctx.{p.TypePropName});";
            if (p.CSharpType.EndsWith("?", StringComparison.Ordinal) && !p.TypePropName.EndsWith("_Nullable", StringComparison.Ordinal))
            {
                sb.Append("            if (value.").Append(p.CSharpName).Append(" is null) { writer.WriteNullValue(); } else { ").Append(writeExpr).Append(" }\n");
            }
            else
            {
                sb.Append("            ").Append(writeExpr).Append('\n');
            }
        }

        sb.Append("            writer.WriteEndObject();\n        }\n    }\n");
    }

    private static void AppendPolymorphicConverter(StringBuilder sb, StjTypeDescriptorModel desc)
    {
        var disc = NamingConventions.EscapeStringLiteral(desc.DiscriminatorProp ?? "$type");
        sb.Append("\n    private sealed class Conv_").Append(desc.PropName)
          .Append("(CailsGeneratedJsonContext ctx) : JsonConverter<").Append(desc.CSharpClosedType).Append(">\n    {\n");

        sb.Append("        public override ").Append(desc.CSharpClosedType)
          .Append(" Read(ref Utf8JsonReader reader, global::System.Type typeToConvert, JsonSerializerOptions options)\n        {\n");
        sb.Append("            using var doc = JsonDocument.ParseValue(ref reader);\n");
        sb.Append("            var root = doc.RootElement;\n");
        sb.Append("            var tag = root.TryGetProperty(\"").Append(disc).Append("\", out var d) ? d.GetString() : null;\n");
        sb.Append("            return tag switch\n            {\n");
        foreach (var v in desc.Variants)
        {
            sb.Append("                \"").Append(NamingConventions.EscapeStringLiteral(v.TagValue))
              .Append("\" => JsonSerializer.Deserialize(root, ctx.").Append(v.VariantTsName).Append(")!,\n");
        }

        sb.Append("                _ => throw new JsonException($\"Unknown discriminator '{tag}'.\"),\n            };\n        }\n\n");

        sb.Append("        public override void Write(Utf8JsonWriter writer, ").Append(desc.CSharpClosedType)
          .Append(" value, JsonSerializerOptions options)\n        {\n");
        sb.Append("            switch (value)\n            {\n");
        foreach (var v in desc.Variants)
        {
            sb.Append("                case ").Append(v.VariantCSharpType).Append(" v: JsonSerializer.Serialize(writer, v, ctx.")
              .Append(v.VariantTsName).Append("); break;\n");
        }

        sb.Append("                default: throw new JsonException(\"Unknown polymorphic subtype.\");\n            }\n        }\n    }\n");
    }
}
