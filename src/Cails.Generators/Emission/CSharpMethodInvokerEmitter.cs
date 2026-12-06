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
            sb.Append("(args, ctx) => InvokeStream_").Append(Sanitize(svc.ServiceName)).Append('_').Append(Sanitize(method.ExposedName)).Append("(args, ctx)));\n");
            return;
        }

        var isAsync = method.ReturnKind is MethodReturnKind.TaskVoid or MethodReturnKind.TaskValue
            or MethodReturnKind.ValueTaskVoid or MethodReturnKind.ValueTaskValue;
        sb.Append(isAsync ? "async (args, ctx) =>\n" : "(args, ctx) =>\n");
        sb.Append("        {\n");
        AppendArgumentExtraction(sb, svc, method, "            ");
        var callArgs = BuildCallArgumentList(method);
        AppendInvocationAndReturn(sb, method, callArgs, "            ");
        sb.Append("        }));\n");
    }

    public static void AppendStreamHelper(StringBuilder sb, ServiceModel svc, MethodModel method)
    {
        sb.Append("\n    private static async global::System.Collections.Generic.IAsyncEnumerable<global::System.Text.Json.JsonElement> InvokeStream_")
          .Append(Sanitize(svc.ServiceName)).Append('_').Append(Sanitize(method.ExposedName))
          .Append("(global::System.Text.Json.JsonElement args, global::Cails.Core.Bridge.Invocation.CallContext ctx)\n");
        sb.Append("    {\n");
        AppendArgumentExtraction(sb, svc, method, "        ");
        var callArgs = BuildCallArgumentList(method);
        sb.Append("        await foreach (var item in svc.").Append(method.CSharpName).Append('(').Append(callArgs)
          .Append(").WithCancellation(ctx.CancellationToken).ConfigureAwait(false))\n");
        sb.Append("        {\n");
        sb.Append("            yield return ").Append(CSharpValueCodecEmitter.BuildSerializeExpr("item", method.ReturnType!)).Append(";\n");
        sb.Append("        }\n");
        sb.Append("    }\n");
    }

    private static void AppendArgumentExtraction(StringBuilder sb, ServiceModel svc, MethodModel method, string indent)
    {
        sb.Append(indent).Append("var svc = global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<")
          .Append(svc.CSharpFullType).Append(">(ctx.RequestServices);\n");

        if (method.Parameters.Any(p => p.SpecialKind == SpecialParamKind.None))
        {
            sb.Append(indent).Append("var argCount = args.ValueKind == global::System.Text.Json.JsonValueKind.Array ? args.GetArrayLength() : 0;\n");
        }

        var wireIdx = 0;
        for (var i = 0; i < method.Parameters.Length; i++)
        {
            var p = method.Parameters[i];
            if (p.SpecialKind != SpecialParamKind.None) { continue; }

            var varName = $"p{i}";
            sb.Append(indent).Append(p.Type.CSharpType).Append(' ').Append(varName).Append(";\n");
            sb.Append(indent).Append("if (").Append(wireIdx).Append(" < argCount && args[").Append(wireIdx)
              .Append("].ValueKind != global::System.Text.Json.JsonValueKind.Undefined)\n");
            sb.Append(indent).Append("{\n");
            CSharpValueCodecEmitter.AppendDeserializeAssignment(sb, varName, $"args[{wireIdx}]", p.Type, indent + "    ");
            sb.Append(indent).Append("}\n");
            sb.Append(indent).Append("else\n");
            sb.Append(indent).Append("{\n");
            if (p.HasDefault)
            {
                sb.Append(indent).Append("    ").Append(varName).Append(" = ").Append(p.CSharpDefaultExpr ?? "default").Append(";\n");
            }
            else
            {
                sb.Append(indent).Append("    throw new global::Cails.Core.Exceptions.CailsException(\"INVALID_ARGS\", \"Missing required argument '")
                  .Append(NamingConventions.EscapeStringLiteral(p.Name)).Append("'.\");\n");
            }

            sb.Append(indent).Append("}\n");
            wireIdx++;
        }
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
                _ => $"p{i}",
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
                sb.Append(indent).Append("return global::System.Threading.Tasks.ValueTask.FromResult<global::System.Text.Json.JsonElement>(default);\n");
                break;
            case MethodReturnKind.SyncValue:
                sb.Append(indent).Append("var result = ").Append(call).Append(";\n");
                sb.Append(indent).Append("return global::System.Threading.Tasks.ValueTask.FromResult(").Append(CSharpValueCodecEmitter.BuildSerializeExpr("result", method.ReturnType!)).Append(");\n");
                break;
            case MethodReturnKind.TaskVoid:
            case MethodReturnKind.ValueTaskVoid:
                sb.Append(indent).Append("await ").Append(call).Append(".ConfigureAwait(false);\n");
                sb.Append(indent).Append("return default;\n");
                break;
            case MethodReturnKind.TaskValue:
            case MethodReturnKind.ValueTaskValue:
                sb.Append(indent).Append("var result = await ").Append(call).Append(".ConfigureAwait(false);\n");
                sb.Append(indent).Append("return ").Append(CSharpValueCodecEmitter.BuildSerializeExpr("result", method.ReturnType!)).Append(";\n");
                break;
        }
    }

    private static string Sanitize(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value) { sb.Append(char.IsLetterOrDigit(ch) ? ch : '_'); }
        return sb.ToString();
    }
}
