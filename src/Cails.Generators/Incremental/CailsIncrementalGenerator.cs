using Cails.Generators.Analysis;
using Cails.Generators.Emission;
using Cails.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cails.Generators.Incremental;

/// <summary>
/// Incremental Roslyn source generator emitting reflection-free AOT C# service dispatchers,
/// <c>System.Text.Json</c> serializer contexts, diagnostics (<c>CAILS001</c>–<c>CAILS004</c>),
/// and deterministic TypeScript binding manifests.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class CailsIncrementalGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var services = context.SyntaxProvider.ForAttributeWithMetadataName(
            WellKnownMetadataNames.CailsServiceAttribute,
            predicate: static (node, _) => node is ClassDeclarationSyntax,
            transform: static (ctx, ct) => ctx.TargetSymbol is INamedTypeSymbol sym
                ? CompilationApiFingerprinter.GetOrExtractService(ctx.SemanticModel.Compilation, sym, ct)
                : null)
            .Where(static m => m is not null)
            .Select(static (m, _) => m!)
            .WithTrackingName("CailsServices");

        context.RegisterSourceOutput(services, static (spc, service) =>
        {
            foreach (var diag in service.Diagnostics)
            {
                spc.ReportDiagnostic(diag.ToDiagnostic());
            }
        });

        var localErrors = context.SyntaxProvider.ForAttributeWithMetadataName(
            WellKnownMetadataNames.CailsErrorCodeAttribute,
            predicate: static (node, _) => node is ClassDeclarationSyntax cds && cds.BaseList is not null,
            transform: static (ctx, _) => ctx.TargetSymbol is INamedTypeSymbol sym ? ContractScanner.ExtractError(sym) : null)
            .Where(static m => m is not null)
            .Select(static (m, _) => m!)
            .WithTrackingName("CailsLocalErrors");

        var localEvents = context.SyntaxProvider.ForAttributeWithMetadataName(
            WellKnownMetadataNames.CailsEventAttribute,
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: static (ctx, _) => ctx.TargetSymbol is INamedTypeSymbol sym ? ContractScanner.ExtractEvent(sym) : null)
            .Where(static m => m is not null)
            .Select(static (m, _) => m!)
            .WithTrackingName("CailsLocalEvents");

        var referencedContracts = context.CompilationProvider
            .Select(static (comp, ct) => ReferencedAssemblyScanner.Scan(comp, ct))
            .WithTrackingName("CailsReferencedContracts");

        var assemblyName = context.CompilationProvider
            .Select(static (comp, _) => comp.AssemblyName ?? "CailsApp")
            .WithTrackingName("CailsAssemblyName");

        var combined = services.Collect()
            .Combine(localErrors.Collect())
            .Combine(localEvents.Collect())
            .Combine(referencedContracts)
            .Combine(assemblyName)
            .Select(static (tuple, _) => BuildCombinedModel(
                tuple.Right,
                tuple.Left.Left.Left.Left,
                tuple.Left.Left.Left.Right,
                tuple.Left.Left.Right,
                tuple.Left.Right))
            .WithTrackingName("CailsCombinedModel");

        context.RegisterSourceOutput(combined, static (spc, model) =>
        {
            if (model.Services.Length == 0 && model.Errors.Length == 0 && model.Events.Length == 0)
            {
                return;
            }

            spc.AddSource("CailsGeneratedJsonContext.g.cs", CSharpJsonContextEmitter.Emit(model));
            spc.AddSource("CailsGeneratedRegistry.g.cs", CSharpRegistryEmitter.Emit(model));
            spc.AddSource("CailsGeneratedServiceExtensions.g.cs", CSharpServiceExtensionsEmitter.Emit(model));
            var tsFiles = TypeScriptBundleBuilder.Build(model);
            spc.AddSource("CailsGeneratedBindingsManifest.g.cs", CSharpManifestEmitter.Emit(tsFiles));
        });
    }

    private static CombinedGenerationModel BuildCombinedModel(
        string assemblyName,
        System.Collections.Immutable.ImmutableArray<ServiceModel> services,
        System.Collections.Immutable.ImmutableArray<ErrorContractModel> localErrors,
        System.Collections.Immutable.ImmutableArray<EventContractModel> localEvents,
        ReferencedContractsModel referenced)
    {
        var sortedServices = services.OrderBy(s => s.ServiceName, StringComparer.Ordinal).ToArray();
        var errorDict = new SortedDictionary<string, ErrorContractModel>(StringComparer.Ordinal);
        foreach (var e in referenced.Errors) { errorDict[e.Code] = e; }
        foreach (var e in localErrors) { errorDict[e.Code] = e; }

        var eventDict = new SortedDictionary<string, EventContractModel>(StringComparer.Ordinal);
        foreach (var ev in referenced.Events) { eventDict[ev.EventName] = ev; }
        foreach (var ev in localEvents) { eventDict[ev.EventName] = ev; }

        return new CombinedGenerationModel(
            assemblyName,
            new EquatableArray<ServiceModel>(sortedServices),
            new EquatableArray<ErrorContractModel>(errorDict.Values.ToArray()),
            new EquatableArray<EventContractModel>(eventDict.Values.ToArray()));
    }
}
