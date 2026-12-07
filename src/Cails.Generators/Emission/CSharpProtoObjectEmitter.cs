using System.Globalization;
using System.Text;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;

namespace Cails.Generators.Emission;

internal static class CSharpProtoObjectEmitter
{
    public static void AppendObjectCodec(StringBuilder sb, StjTypeDescriptorModel d, SortedDictionary<string, StjTypeDescriptorModel> descs)
    {
        sb.Append("    internal static void WriteField_").Append(d.PropName)
          .Append("(global::Cails.Core.Bridge.Protobuf.ProtoWriter w, int tag, ").Append(d.CSharpClosedType).Append("? v)\n");
        sb.Append("    { if (v is null) { return; } w.WriteSubMessage(tag, sub => WriteMessage_").Append(d.PropName).Append("(sub, v)); }\n\n");
        sb.Append("    internal static void WriteMessage_").Append(d.PropName)
          .Append("(global::Cails.Core.Bridge.Protobuf.ProtoWriter w, ").Append(d.CSharpClosedType).Append(" v)\n    {\n");
        foreach (var p in d.Props)
        {
            var tag = p.FieldTag.ToString(CultureInfo.InvariantCulture);
            if (p.CSharpType.EndsWith("?", StringComparison.Ordinal))
            {
                sb.Append("        if (v.").Append(p.CSharpName).Append(" is not null) { WriteField_")
                  .Append(p.TypePropName).Append("(w, ").Append(tag).Append(", v.").Append(p.CSharpName).Append("); }\n");
            }
            else
            {
                sb.Append("        WriteField_").Append(p.TypePropName).Append("(w, ").Append(tag).Append(", v.").Append(p.CSharpName).Append(");\n");
            }
        }

        sb.Append("    }\n\n");
        sb.Append("    internal static ").Append(d.CSharpClosedType).Append(" ReadField_").Append(d.PropName)
          .Append("(ref global::Cails.Core.Bridge.Protobuf.ProtoReader r)\n");
        sb.Append("    { var sub = new global::Cails.Core.Bridge.Protobuf.ProtoReader(r.ReadLengthDelimitedSpan()); return ReadMessage_").Append(d.PropName).Append("(ref sub); }\n\n");
        sb.Append("    internal static ").Append(d.CSharpClosedType).Append(" ReadMessage_").Append(d.PropName)
          .Append("(ref global::Cails.Core.Bridge.Protobuf.ProtoReader r)\n    {\n");

        var needsHas = new bool[d.Props.Length];
        for (var i = 0; i < d.Props.Length; i++) { needsHas[i] = d.Props[i].IsSettable; }
        foreach (var cp in d.CtorParams)
        {
            var mi = FindPropIndex(d.Props, cp.JsonName);
            if (mi >= 0 && cp.DefaultExpr != "default!") { needsHas[mi] = true; }
        }

        for (var i = 0; i < d.Props.Length; i++)
        {
            var p = d.Props[i];
            var idx = i.ToString(CultureInfo.InvariantCulture);
            sb.Append("        ").Append(p.CSharpType).Append(" p").Append(idx).Append(" = ")
              .Append(DefaultPropInitializer(p, descs)).Append(';');
            if (needsHas[i]) { sb.Append(" var h").Append(idx).Append(" = false;"); }
            sb.Append('\n');
        }

        sb.Append("        while (r.TryReadTag(out var f, out var wt))\n        {\n            switch (f)\n            {\n");
        for (var i = 0; i < d.Props.Length; i++)
        {
            var p = d.Props[i];
            var idx = i.ToString(CultureInfo.InvariantCulture);
            var tag = p.FieldTag.ToString(CultureInfo.InvariantCulture);
            sb.Append("                case ").Append(tag).Append(": p").Append(idx).Append(" = ReadField_")
              .Append(p.TypePropName).Append("(ref r);");
            if (needsHas[i]) { sb.Append(" h").Append(idx).Append(" = true;"); }
            sb.Append(" break;\n");
        }

        sb.Append("                default: r.SkipField(wt); break;\n            }\n        }\n");
        var ctorArgs = new List<string>(d.CtorParams.Length);
        foreach (var cp in d.CtorParams)
        {
            var matchIdx = FindPropIndex(d.Props, cp.JsonName);
            if (matchIdx >= 0)
            {
                var idxStr = matchIdx.ToString(CultureInfo.InvariantCulture);
                ctorArgs.Add(cp.DefaultExpr != "default!" ? $"(h{idxStr} ? p{idxStr} : {cp.DefaultExpr})" : $"p{idxStr}");
            }
            else
            {
                ctorArgs.Add(cp.DefaultExpr);
            }
        }

        var initAssignments = new List<string>();
        var postSetIndices = new List<int>();
        for (var i = 0; i < d.Props.Length; i++)
        {
            var p = d.Props[i];
            if (!p.MatchedByCtor && (p.IsInitOnly || p.IsRequired)) { initAssignments.Add($"{p.CSharpName} = p{i.ToString(CultureInfo.InvariantCulture)}"); }
            else if (p.IsSettable) { postSetIndices.Add(i); }
        }

        sb.Append("        var obj = new ").Append(d.CSharpClosedType).Append('(').Append(string.Join(", ", ctorArgs)).Append(')');
        if (initAssignments.Count > 0) { sb.Append(" { ").Append(string.Join(", ", initAssignments)).Append(" }"); }
        sb.Append(";\n");

        foreach (var i in postSetIndices)
        {
            var idx = i.ToString(CultureInfo.InvariantCulture);
            sb.Append("        if (h").Append(idx).Append(") { obj.").Append(d.Props[i].CSharpName).Append(" = p").Append(idx).Append("; }\n");
        }

        sb.Append("        return obj;\n    }\n\n");
    }

    public static void AppendPolymorphicCodec(StringBuilder sb, StjTypeDescriptorModel d)
    {
        sb.Append("    internal static void WriteField_").Append(d.PropName)
          .Append("(global::Cails.Core.Bridge.Protobuf.ProtoWriter w, int tag, ").Append(d.CSharpClosedType).Append("? v)\n");
        sb.Append("    { if (v is null) { return; } w.WriteSubMessage(tag, sub => WriteMessage_").Append(d.PropName).Append("(sub, v)); }\n\n");
        sb.Append("    internal static void WriteMessage_").Append(d.PropName)
          .Append("(global::Cails.Core.Bridge.Protobuf.ProtoWriter w, ").Append(d.CSharpClosedType).Append(" v)\n    {\n");
        for (var i = 0; i < d.Variants.Length; i++)
        {
            var v = d.Variants[i];
            var idx = i.ToString(CultureInfo.InvariantCulture);
            var tag = (i + 1).ToString(CultureInfo.InvariantCulture);
            sb.Append("        if (v is ").Append(v.VariantCSharpType).Append(" v").Append(idx)
              .Append(") { WriteField_").Append(v.VariantTsName).Append("(w, ").Append(tag).Append(", v").Append(idx).Append("); return; }\n");
        }

        sb.Append("    }\n\n");
        sb.Append("    internal static ").Append(d.CSharpClosedType).Append(" ReadField_").Append(d.PropName)
          .Append("(ref global::Cails.Core.Bridge.Protobuf.ProtoReader r)\n");
        sb.Append("    { var sub = new global::Cails.Core.Bridge.Protobuf.ProtoReader(r.ReadLengthDelimitedSpan()); return ReadMessage_").Append(d.PropName).Append("(ref sub); }\n\n");
        sb.Append("    internal static ").Append(d.CSharpClosedType).Append(" ReadMessage_").Append(d.PropName)
          .Append("(ref global::Cails.Core.Bridge.Protobuf.ProtoReader r)\n    {\n");
        sb.Append("        ").Append(d.CSharpClosedType).Append("? res = null;\n        while (r.TryReadTag(out var f, out var wt))\n        {\n            switch (f)\n            {\n");
        for (var i = 0; i < d.Variants.Length; i++)
        {
            var tag = (i + 1).ToString(CultureInfo.InvariantCulture);
            sb.Append("                case ").Append(tag).Append(": res = ReadField_").Append(d.Variants[i].VariantTsName).Append("(ref r); break;\n");
        }

        sb.Append("                default: r.SkipField(wt); break;\n            }\n        }\n        return res!;\n    }\n\n");
    }

    private static string DefaultPropInitializer(StjObjectPropModel prop, SortedDictionary<string, StjTypeDescriptorModel> descs)
    {
        if (prop.CSharpType.EndsWith("?", StringComparison.Ordinal)) { return "default"; }
        if (descs.TryGetValue(prop.TypePropName, out var desc))
        {
            if (desc.Kind == StjTypeKind.Collection)
            {
                return desc.MaterializeKind switch
                {
                    "Array" => $"global::System.Array.Empty<{desc.InnerCSharpType}>()",
                    "ImmutableArray" => $"global::System.Collections.Immutable.ImmutableArray<{desc.InnerCSharpType}>.Empty",
                    _ => $"new global::System.Collections.Generic.List<{desc.InnerCSharpType}>()",
                };
            }

            if (desc.Kind == StjTypeKind.StringDictionary) { return $"new global::System.Collections.Generic.Dictionary<string, {desc.InnerCSharpType}>()"; }
            if (desc.ScalarConverterProp == "StringConverter") { return "string.Empty"; }
            if (desc.ScalarConverterProp == "ByteArrayConverter") { return "global::System.Array.Empty<byte>()"; }
            if (desc.ScalarConverterProp == "ReadOnlyMemoryByteConverter") { return "global::System.ReadOnlyMemory<byte>.Empty"; }
        }

        return "default!";
    }

    private static int FindPropIndex(EquatableArray<StjObjectPropModel> props, string jsonName)
    {
        for (var i = 0; i < props.Length; i++)
        {
            if (string.Equals(props[i].JsonName, jsonName, StringComparison.OrdinalIgnoreCase)) { return i; }
        }

        return -1;
    }
}
