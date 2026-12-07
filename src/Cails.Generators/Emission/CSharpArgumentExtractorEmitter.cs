using System.Globalization;
using System.Text;
using Cails.Generators.Analysis;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;

namespace Cails.Generators.Emission;

internal static class CSharpArgumentExtractorEmitter
{
    public static void AppendArgumentExtraction(StringBuilder sb, ServiceModel svc, MethodModel method, string indent)
    {
        sb.Append(indent).Append("var svc = global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<")
          .Append(svc.CSharpFullType).Append(">(ctx.RequestServices);\n");

        var wireParams = new List<(int Index, ParameterModel Param)>();
        for (var i = 0; i < method.Parameters.Length; i++)
        {
            if (method.Parameters[i].SpecialKind == SpecialParamKind.None) { wireParams.Add((i, method.Parameters[i])); }
        }

        if (wireParams.Count == 0) { return; }

        foreach (var (idx, p) in wireParams)
        {
            var idxStr = idx.ToString(CultureInfo.InvariantCulture);
            var init = p.Type.IsNullable ? "default" : "default!";
            sb.Append(indent).Append(p.Type.CSharpType).Append(" p").Append(idxStr)
              .Append(" = ").Append(init).Append("; var h").Append(idxStr).Append(" = false;");
            if (p.UsesNullSentinel) { sb.Append(" var n").Append(idxStr).Append(" = false;"); }
            sb.Append('\n');
        }

        sb.Append(indent).Append("if (!req.IsEmpty)\n").Append(indent).Append("{\n");
        sb.Append(indent).Append("    var r = new global::Cails.Core.Bridge.Protobuf.ProtoReader(req.Span);\n");
        sb.Append(indent).Append("    while (r.TryReadTag(out var f, out var wt))\n").Append(indent).Append("    {\n");
        sb.Append(indent).Append("        switch (f)\n").Append(indent).Append("        {\n");
        foreach (var (idx, p) in wireParams)
        {
            var idxStr = idx.ToString(CultureInfo.InvariantCulture);
            var tagStr = p.FieldTag.ToString(CultureInfo.InvariantCulture);
            var readExpr = p.Type.IsReadOnlyMemoryByte
                ? "new global::System.ReadOnlyMemory<byte>(r.ReadBytes())"
                : $"CailsGeneratedProtoCodecs.ReadField_{p.Type.JsonTypePropertyName}(ref r)";
            sb.Append(indent).Append("            case ").Append(tagStr).Append(": p").Append(idxStr)
              .Append(" = ").Append(readExpr).Append("; h").Append(idxStr).Append(" = true; break;\n");
            if (p.UsesNullSentinel)
            {
                var nullTagStr = (1000 + p.FieldTag).ToString(CultureInfo.InvariantCulture);
                sb.Append(indent).Append("            case ").Append(nullTagStr).Append(": n").Append(idxStr)
                  .Append(" = r.ReadBool(); break;\n");
            }
        }

        sb.Append(indent).Append("            default: r.SkipField(wt); break;\n        }\n    }\n").Append(indent).Append("}\n");

        foreach (var (idx, p) in wireParams)
        {
            var idxStr = idx.ToString(CultureInfo.InvariantCulture);
            sb.Append(indent).Append("if (!h").Append(idxStr).Append(")\n").Append(indent).Append("{\n");
            if (p.UsesNullSentinel)
            {
                sb.Append(indent).Append("    p").Append(idxStr).Append(" = n").Append(idxStr)
                  .Append(" ? default : ").Append(p.CSharpDefaultExpr ?? "default").Append(";\n");
            }
            else if (p.HasDefault)
            {
                sb.Append(indent).Append("    p").Append(idxStr).Append(" = ").Append(p.CSharpDefaultExpr ?? "default").Append(";\n");
            }
            else if (p.Type.IsNullable)
            {
                sb.Append(indent).Append("    p").Append(idxStr).Append(" = default;\n");
            }
            else
            {
                sb.Append(indent).Append("    throw new global::Cails.Core.Exceptions.CailsException(\"INVALID_ARGS\", \"Missing required argument '")
                  .Append(NamingConventions.EscapeStringLiteral(p.Name)).Append("'.\");\n");
            }

            sb.Append(indent).Append("}\n");
        }
    }
}
