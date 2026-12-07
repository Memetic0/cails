using Cails.Generators.Diagnostics.Types;
using Cails.Generators.Models;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class ServiceExtractor
{
    public static ServiceModel Extract(Compilation? compilation, INamedTypeSymbol serviceSymbol, CancellationToken ct)
    {
        var fullType = serviceSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var serviceName = GetServiceName(serviceSymbol);
        var diagnostics = new List<DiagnosticReportInfo>();
        var collector = new DtoGraphCollector(compilation, diagnostics, ct);
        var stjCollector = new StjDescriptorCollector(compilation, diagnostics, ct);
        var methods = new List<MethodModel>();
        var seenExposedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var method in serviceSymbol.GetMembers().OfType<IMethodSymbol>())
        {
            ct.ThrowIfCancellationRequested();
            if (method.MethodKind != MethodKind.Ordinary || method.IsStatic || method.DeclaredAccessibility != Accessibility.Public)
            {
                continue;
            }

            if (HasAttribute(method, WellKnownMetadataNames.CailsIgnoreAttribute))
            {
                continue;
            }

            var exposedName = GetMethodExposedName(method);
            if (!seenExposedNames.Add(exposedName))
            {
                DiagnosticReportInfo.TryAdd(diagnostics, compilation, "CAILS002", method.Locations.FirstOrDefault(), [exposedName, serviceName], ct);
                continue;
            }

            var extracted = MethodSignatureExtractor.Extract(compilation, method, serviceName, exposedName, collector, stjCollector, diagnostics, ct);
            if (extracted is not null)
            {
                methods.Add(extracted);
            }
        }

        var stjArray = stjCollector.Descriptors.OrderBy(d => d.PropName, StringComparer.Ordinal).ToArray();
        return new ServiceModel(
            fullType, serviceName,
            new EquatableArray<MethodModel>(methods.ToArray()),
            new EquatableArray<DtoTypeModel>(collector.Models.ToArray()),
            new EquatableArray<StjTypeDescriptorModel>(stjArray),
            new EquatableArray<DiagnosticReportInfo>(diagnostics.ToArray()),
            XmlDocExtractor.ExtractSummary(serviceSymbol));
    }

    private static string GetServiceName(INamedTypeSymbol symbol)
    {
        var attr = symbol.GetAttributes().FirstOrDefault(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsServiceAttribute, StringComparison.Ordinal));
        if (attr is not null)
        {
            foreach (var kv in attr.NamedArguments)
            {
                if (kv.Key == "Name" && kv.Value.Value is string s && !string.IsNullOrWhiteSpace(s)) { return s; }
            }
        }

        return symbol.Name;
    }

    private static string GetMethodExposedName(IMethodSymbol method)
    {
        var attr = method.GetAttributes().FirstOrDefault(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsMethodAttribute, StringComparison.Ordinal));
        if (attr is not null)
        {
            if (attr.ConstructorArguments.Length > 0 && attr.ConstructorArguments[0].Value is string ctorName && !string.IsNullOrWhiteSpace(ctorName))
            {
                return ctorName;
            }

            foreach (var kv in attr.NamedArguments)
            {
                if (kv.Key == "Name" && kv.Value.Value is string propName && !string.IsNullOrWhiteSpace(propName)) { return propName; }
            }
        }

        return method.Name;
    }

    private static bool HasAttribute(ISymbol symbol, string metadataName)
        => symbol.GetAttributes().Any(a => string.Equals(a.AttributeClass?.ToDisplayString(), metadataName, StringComparison.Ordinal));
}
