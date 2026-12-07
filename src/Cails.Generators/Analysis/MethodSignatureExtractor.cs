using Cails.Generators.Diagnostics.Types;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cails.Generators.Analysis;

internal static class MethodSignatureExtractor
{
    public static MethodModel? Extract(
        Compilation? compilation,
        IMethodSymbol method,
        string serviceName,
        string exposedName,
        DtoGraphCollector collector,
        StjDescriptorCollector stjCollector,
        List<DiagnosticReportInfo> diagnostics,
        CancellationToken ct)
    {
        if (method.IsGenericMethod)
        {
            DiagnosticReportInfo.TryAdd(diagnostics, compilation, "CAILS001", method.Locations.FirstOrDefault(), [method.Name, serviceName, exposedName], ct);
            return null;
        }

        var (returnKind, unwrappedReturn) = UnwrapReturnType(method.ReturnType);
        TypeUsageModel? mappedReturn = null;
        if (unwrappedReturn is not null)
        {
            var retInt64Str = method.GetReturnTypeAttributes().Any(a =>
                string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsInt64AsStringAttribute, StringComparison.Ordinal));
            mappedReturn = TypeMapper.MapType(unwrappedReturn, retInt64Str, allowTypeParameters: false, collector);
            if (mappedReturn is null)
            {
                DiagnosticReportInfo.TryAdd(diagnostics, compilation, "CAILS001", method.Locations.FirstOrDefault(), [unwrappedReturn.ToDisplayString(), serviceName, exposedName], ct);
                return null;
            }

            stjCollector.Collect(unwrappedReturn);
        }

        var paramDocs = XmlDocExtractor.ExtractParamDocs(method);
        var wireParamSymbols = new List<ISymbol>();
        var rawParams = new List<(IParameterSymbol Symbol, SpecialParamKind Special, TypeUsageModel? Usage, string? Doc)>(method.Parameters.Length);
        var hasCancellationToken = false;
        IParameterSymbol? ctParamSeen = null;

        foreach (var p in method.Parameters)
        {
            var pFull = p.Type.ToDisplayString();
            if (string.Equals(pFull, WellKnownMetadataNames.CancellationToken, StringComparison.Ordinal))
            {
                hasCancellationToken = true; ctParamSeen = p; rawParams.Add((p, SpecialParamKind.CancellationToken, null, null)); continue;
            }
            if (string.Equals(pFull, WellKnownMetadataNames.CallContext, StringComparison.Ordinal)) { rawParams.Add((p, SpecialParamKind.CallContext, null, null)); continue; }
            if (ctParamSeen is not null) { DiagnosticReportInfo.TryAdd(diagnostics, compilation, "CAILS004", ctParamSeen.Locations.FirstOrDefault(), [ctParamSeen.Name, serviceName, exposedName], ct); return null; }

            var pInt64Str = p.GetAttributes().Any(a => string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsInt64AsStringAttribute, StringComparison.Ordinal));
            var mappedParam = TypeMapper.MapType(p.Type, pInt64Str, allowTypeParameters: false, collector);
            if (mappedParam is null) { DiagnosticReportInfo.TryAdd(diagnostics, compilation, "CAILS001", p.Locations.FirstOrDefault(), [p.Type.ToDisplayString(), serviceName, exposedName], ct); return null; }

            stjCollector.Collect(p.Type);
            paramDocs.TryGetValue(p.Name, out var pDoc);
            wireParamSymbols.Add(p);
            rawParams.Add((p, SpecialParamKind.None, mappedParam, pDoc));
        }

        var wireTags = FieldTagAllocator.Allocate(
            wireParamSymbols, $"{serviceName}.{exposedName}", compilation, diagnostics, reserveNullSentinelRange: true, ct);
        var paramModels = new List<ParameterModel>(rawParams.Count);
        var wireIdx = 0;
        foreach (var (p, special, usage, pDoc) in rawParams)
        {
            if (special == SpecialParamKind.CancellationToken) { paramModels.Add(CreateSpecialParam(p, "global::System.Threading.CancellationToken", special)); }
            else if (special == SpecialParamKind.CallContext) { paramModels.Add(CreateSpecialParam(p, "global::Cails.Core.Bridge.Invocation.CallContext", special)); }
            else
            {
                paramModels.Add(new ParameterModel(
                    p.Name, NamingConventions.ToCamelCase(p.Name), usage!, SpecialParamKind.None,
                    p.HasExplicitDefaultValue, p.HasExplicitDefaultValue ? NamingConventions.FormatCSharpDefaultLiteral(p) : null, pDoc, wireTags[wireIdx++]));
            }
        }

        if (returnKind == MethodReturnKind.AsyncStream && !hasCancellationToken)
        {
            DiagnosticReportInfo.TryAdd(diagnostics, compilation, "CAILS003", method.Locations.FirstOrDefault(), [serviceName, exposedName, "returns IAsyncEnumerable<T> without a trailing CancellationToken parameter"], ct);
        }
        else if (returnKind is MethodReturnKind.Void or MethodReturnKind.SyncValue && HasBlockingCall(compilation, method, ct))
        {
            DiagnosticReportInfo.TryAdd(diagnostics, compilation, "CAILS003", method.Locations.FirstOrDefault(), [serviceName, exposedName, "contains a blocking synchronous call; prefer async Task/ValueTask"], ct);
        }

        return new MethodModel(
            method.Name, exposedName, NamingConventions.ToCamelCase(exposedName),
            returnKind, mappedReturn, new EquatableArray<ParameterModel>(paramModels.ToArray()),
            XmlDocExtractor.ExtractSummary(method));
    }

    private static ParameterModel CreateSpecialParam(IParameterSymbol p, string csType, SpecialParamKind kind)
    {
        var emptyUsage = new TypeUsageModel(csType, string.Empty, string.Empty, string.Empty, false, false, false, false, EquatableArray<string>.Empty, EquatableArray<string>.Empty);
        return new ParameterModel(p.Name, NamingConventions.ToCamelCase(p.Name), emptyUsage, kind, false, null, null);
    }

    private static (MethodReturnKind Kind, ITypeSymbol? Unwrapped) UnwrapReturnType(ITypeSymbol ret)
    {
        if (ret.SpecialType == SpecialType.System_Void) { return (MethodReturnKind.Void, null); }
        var orig = ret.OriginalDefinition.ToDisplayString();
        if (orig == "System.Threading.Tasks.Task") { return (MethodReturnKind.TaskVoid, null); }
        if (orig == "System.Threading.Tasks.ValueTask") { return (MethodReturnKind.ValueTaskVoid, null); }
        if (ret is INamedTypeSymbol nt && nt.IsGenericType)
        {
            if (orig == "System.Threading.Tasks.Task<TResult>") { return (MethodReturnKind.TaskValue, nt.TypeArguments[0]); }
            if (orig == "System.Threading.Tasks.ValueTask<TResult>") { return (MethodReturnKind.ValueTaskValue, nt.TypeArguments[0]); }
            if (orig == "System.Collections.Generic.IAsyncEnumerable<T>") { return (MethodReturnKind.AsyncStream, nt.TypeArguments[0]); }
        }

        return (MethodReturnKind.SyncValue, ret);
    }

    private static bool HasBlockingCall(Compilation? compilation, IMethodSymbol method, CancellationToken ct)
    {
        foreach (var sr in method.DeclaringSyntaxReferences)
        {
            if (sr.GetSyntax(ct) is not MethodDeclarationSyntax mds) { continue; }
            var model = compilation is not null && compilation.ContainsSyntaxTree(sr.SyntaxTree)
                ? compilation.GetSemanticModel(sr.SyntaxTree)
                : null;
            foreach (var ma in mds.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                var name = ma.Name.Identifier.Text;
                if (name is not ("Sleep" or "Wait" or "Result" or "GetResult")) { continue; }
                if (model is null) { return true; }
                var owner = model.GetSymbolInfo(ma, ct).Symbol?.ContainingType;
                if (owner is not null && IsBlockingOwner(name, owner)) { return true; }
            }
        }

        return false;
    }

    private static bool IsBlockingOwner(string memberName, INamedTypeSymbol owner)
    {
        var orig = owner.OriginalDefinition.ToDisplayString();
        return memberName switch
        {
            "Sleep" => orig == "System.Threading.Thread",
            "Result" => orig is "System.Threading.Tasks.Task<TResult>" or "System.Threading.Tasks.ValueTask<TResult>",
            "GetResult" => orig.StartsWith("System.Runtime.CompilerServices.TaskAwaiter", StringComparison.Ordinal)
                || orig.StartsWith("System.Runtime.CompilerServices.ValueTaskAwaiter", StringComparison.Ordinal)
                || orig.StartsWith("System.Runtime.CompilerServices.ConfiguredTaskAwaitable", StringComparison.Ordinal)
                || orig.StartsWith("System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable", StringComparison.Ordinal),
            "Wait" => orig is "System.Threading.Tasks.Task" or "System.Threading.Tasks.Task<TResult>"
                || InheritsFrom(owner, "System.Threading.WaitHandle"),
            _ => false,
        };
    }

    private static bool InheritsFrom(INamedTypeSymbol type, string baseFullName)
    {
        for (var curr = type; curr is not null; curr = curr.BaseType)
        {
            if (string.Equals(curr.ToDisplayString(), baseFullName, StringComparison.Ordinal)) { return true; }
        }

        return false;
    }
}
