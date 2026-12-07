using System.Globalization;
using System.Text;
using Cails.Generators.Analysis;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;

namespace Cails.Generators.Emission;

internal static class CSharpMethodInvokerEmitter
{
    public static void AppendRegistration(StringBuilder sb, ServiceModel svc, MethodModel method)
    {
        var isStream = method.ReturnKind == MethodReturnKind.AsyncStream;
        sb.Append("        registry.Register(global::Cails.Core.Bridge.Invocation.DelegateServiceMethodInvoker.")
          .Append(isStream ? "CreateStream(\"" : "CreateUnary(\"")
          .Append(NamingConventions.EscapeStringLiteral(svc.ServiceName)).Append("\", \"")
          .Append(NamingConventions.EscapeStringLiteral(method.ExposedName)).Append("\", ");

        if (isStream)
        {
            sb.Append("(req, ctx) => InvokeStream_").Append(Sanitize(svc.ServiceName)).Append('_').Append(Sanitize(method.ExposedName)).Append("(req, ctx)));\n");
            return;
        }

        var isAsync = method.ReturnKind is MethodReturnKind.TaskVoid or MethodReturnKind.TaskValue
            or MethodReturnKind.ValueTaskVoid or MethodReturnKind.ValueTaskValue;
        sb.Append(isAsync ? "async (req, ctx) =>\n" : "(req, ctx) =>\n");
        sb.Append("        {\n");
        CSharpArgumentExtractorEmitter.AppendArgumentExtraction(sb, svc, method, "            ");
        AppendInvocationAndReturn(sb, method, BuildCallArgumentList(method), "            ");
        sb.Append("        }));\n");
    }

    public static void AppendStreamHelper(StringBuilder sb, ServiceModel svc, MethodModel method)
    {
        sb.Append("\n    private static async global::System.Collections.Generic.IAsyncEnumerable<global::System.ReadOnlyMemory<byte>> InvokeStream_")
          .Append(Sanitize(svc.ServiceName)).Append('_').Append(Sanitize(method.ExposedName))
          .Append("(global::System.ReadOnlyMemory<byte> req, global::Cails.Core.Bridge.Invocation.CallContext ctx)\n    {\n");
        CSharpArgumentExtractorEmitter.AppendArgumentExtraction(sb, svc, method, "        ");
        sb.Append("        await foreach (var item in svc.").Append(method.CSharpName).Append('(')
          .Append(BuildCallArgumentList(method)).Append(").WithCancellation(ctx.CancellationToken).ConfigureAwait(false))\n        {\n");
        sb.Append("            var w = new global::Cails.Core.Bridge.Protobuf.ProtoWriter(64);\n");
        AppendWriteReturnValue(sb, "item", method.ReturnType!, "            ");
        sb.Append("            yield return w.WrittenMemory;\n        }\n    }\n");
    }

    private static string BuildCallArgumentList(MethodModel method)
    {
        var args = new List<string>(method.Parameters.Length);
        for (var i = 0; i < method.Parameters.Length; i++)
        {
            args.Add(method.Parameters[i].SpecialKind switch
            {
                SpecialParamKind.CancellationToken => "ctx.CancellationToken",
                SpecialParamKind.CallContext => "ctx",
                _ => "p" + i.ToString(CultureInfo.InvariantCulture),
            });
        }

        return string.Join(", ", args);
    }

    private static void AppendInvocationAndReturn(StringBuilder sb, MethodModel method, string callArgs, string indent)
    {
        var call = $"svc.{method.CSharpName}({callArgs})";
        switch (method.ReturnKind)
        {
            case MethodReturnKind.Void:
                sb.Append(indent).Append(call).Append(";\n");
                sb.Append(indent).Append("return global::System.Threading.Tasks.ValueTask.FromResult(global::System.ReadOnlyMemory<byte>.Empty);\n");
                break;
            case MethodReturnKind.SyncValue:
                sb.Append(indent).Append("var result = ").Append(call).Append(";\n");
                sb.Append(indent).Append("var w = new global::Cails.Core.Bridge.Protobuf.ProtoWriter(64);\n");
                AppendWriteReturnValue(sb, "result", method.ReturnType!, indent);
                sb.Append(indent).Append("return global::System.Threading.Tasks.ValueTask.FromResult(w.WrittenMemory);\n");
                break;
            case MethodReturnKind.TaskVoid:
            case MethodReturnKind.ValueTaskVoid:
                sb.Append(indent).Append("await ").Append(call).Append(".ConfigureAwait(false);\n");
                sb.Append(indent).Append("return global::System.ReadOnlyMemory<byte>.Empty;\n");
                break;
            case MethodReturnKind.TaskValue:
            case MethodReturnKind.ValueTaskValue:
                sb.Append(indent).Append("var result = await ").Append(call).Append(".ConfigureAwait(false);\n");
                sb.Append(indent).Append("var w = new global::Cails.Core.Bridge.Protobuf.ProtoWriter(64);\n");
                AppendWriteReturnValue(sb, "result", method.ReturnType!, indent);
                sb.Append(indent).Append("return w.WrittenMemory;\n");
                break;
        }
    }

    private static void AppendWriteReturnValue(StringBuilder sb, string varExpr, TypeUsageModel type, string indent)
    {
        if (type.IsReadOnlyMemoryByte)
        {
            sb.Append(type.IsNullable
                ? $"{indent}if ({varExpr}.HasValue) {{ w.WriteBytesField(1, {varExpr}.Value.Span); }}\n"
                : $"{indent}w.WriteBytesField(1, {varExpr}.Span);\n");
            return;
        }

        if (type.IsNullable)
        {
            sb.Append($"{indent}if ({varExpr} is {{ }} __val) {{ CailsGeneratedProtoCodecs.WriteField_{type.JsonTypePropertyName}(w, 1, __val); }}\n");
            return;
        }

        sb.Append($"{indent}CailsGeneratedProtoCodecs.WriteField_{type.JsonTypePropertyName}(w, 1, {varExpr});\n");
    }

    private static string Sanitize(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value) { sb.Append(char.IsLetterOrDigit(ch) ? ch : '_'); }
        return sb.ToString();
    }
}
