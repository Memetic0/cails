using Cails.Generators.Analysis;
using Cails.Generators.Diagnostics;
using Cails.Generators.Emission;
using Cails.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cails.Generators.Incremental;

/// <summary>
/// Incremental Roslyn source generator emitting reflection-free AOT binary Protobuf codecs,
/// gRPC service dispatchers, Mediator handler registrations, <c>.proto</c> schemas,
/// diagnostics (<c>CAILS001</c>–<c>CAILS006</c>), and deterministic TypeScript binary stubs.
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
                ? CompilationApiFingerprinter.GetOrExtractService(ctx.SemanticModel.Compilation, ctx.TargetNode.SyntaxTree, sym, ct)
                : null)
            .Where(static m => m is not null)
            .Select(static (m, _) => m!)
            .WithTrackingName("CailsServices");

        context.RegisterSourceOutput(services, static (spc, service) =>
        {
            foreach (var diag in service.Diagnostics) { spc.ReportDiagnostic(diag.ToDiagnostic()); }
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

        var mediatorHandlers = context.SyntaxProvider.CreateSyntaxProvider(
            predicate: static (node, _) => node is ClassDeclarationSyntax { BaseList: not null },
            transform: static (ctx, ct) => ctx.SemanticModel.GetDeclaredSymbol(ctx.Node, ct) is INamedTypeSymbol sym
                ? MediatorHandlerScanner.ExtractFromType(sym)
                : EquatableArray<MediatorHandlerModel>.Empty)
            .Where(static arr => arr.Length > 0)
            .WithTrackingName("CailsMediatorHandlers");

        var referencedContracts = context.CompilationProvider
            .Select(static (comp, ct) => ReferencedAssemblyScanner.Scan(comp, ct))
            .WithTrackingName("CailsReferencedContracts");

        var assemblyName = context.CompilationProvider
            .Select(static (comp, _) => comp.AssemblyName ?? "CailsApp")
            .WithTrackingName("CailsAssemblyName");

        var stripBindingsMetadata = context.AnalyzerConfigOptionsProvider
            .Select(static (opts, _) => opts.GlobalOptions.TryGetValue("build_property.CailsStripBindingsMetadata", out var val)
                && string.Equals(val, "true", StringComparison.OrdinalIgnoreCase))
            .WithTrackingName("CailsStripBindingsMetadata");

        var combined = services.Collect()
            .Combine(localErrors.Collect())
            .Combine(localEvents.Collect())
            .Combine(mediatorHandlers.Collect())
            .Combine(referencedContracts)
            .Combine(assemblyName)
            .Select(static (tuple, _) => BuildCombinedModel(
                tuple.Right,
                tuple.Left.Left.Left.Left.Left,
                tuple.Left.Left.Left.Left.Right,
                tuple.Left.Left.Left.Right,
                tuple.Left.Left.Right,
                tuple.Left.Right))
            .Combine(stripBindingsMetadata)
            .WithTrackingName("CailsCombinedModel");

        context.RegisterSourceOutput(combined, static (spc, pair) =>
        {
            var model = pair.Left;
            var stripMetadata = pair.Right;
            if (model.Services.Length == 0 && model.Errors.Length == 0 && model.Events.Length == 0 && model.MediatorHandlers.Length == 0)
            {
                return;
            }

            var (resolvedModel, collisions) = DtoCollisionResolver.Resolve(model);
            foreach (var c in collisions)
            {
                spc.ReportDiagnostic(Diagnostic.Create(
                    CailsDiagnosticDescriptors.DtoNameCollision, Location.None, c.Key, c.ExistingKey, c.RawName, c.Disambiguated));
            }

            var descriptors = CSharpProtoCodecEmitter.CollectAllDescriptors(resolvedModel);
            spc.AddSource("CailsGeneratedProtoCodecs.g.cs", CSharpProtoCodecEmitter.Emit(resolvedModel, descriptors));
            spc.AddSource("CailsGeneratedRegistry.g.cs", CSharpRegistryEmitter.Emit(resolvedModel));
            spc.AddSource("CailsGeneratedServiceExtensions.g.cs", CSharpServiceExtensionsEmitter.Emit(resolvedModel));
            var tsFiles = TypeScriptBundleBuilder.Build(resolvedModel, descriptors);
            spc.AddSource("CailsGeneratedBindingsManifest.g.cs", CSharpManifestEmitter.Emit(tsFiles, stripMetadata));
        });
    }

    private static CombinedGenerationModel BuildCombinedModel(
        string assemblyName,
        System.Collections.Immutable.ImmutableArray<ServiceModel> services,
        System.Collections.Immutable.ImmutableArray<ErrorContractModel> localErrors,
        System.Collections.Immutable.ImmutableArray<EventContractModel> localEvents,
        System.Collections.Immutable.ImmutableArray<EquatableArray<MediatorHandlerModel>> handlerGroups,
        ReferencedContractsModel referenced)
    {
        var sortedServices = services.OrderBy(s => s.ServiceName, StringComparer.Ordinal).ToArray();
        var errorDict = new SortedDictionary<string, ErrorContractModel>(StringComparer.Ordinal);
        foreach (var e in referenced.Errors) { errorDict[e.Code] = e; }
        foreach (var e in localErrors) { errorDict[e.Code] = e; }

        var eventDict = new SortedDictionary<string, EventContractModel>(StringComparer.Ordinal);
        foreach (var ev in referenced.Events) { eventDict[ev.EventName] = ev; }
        foreach (var ev in localEvents) { eventDict[ev.EventName] = ev; }

        var handlers = handlerGroups.SelectMany(static g => g)
            .OrderBy(h => h.HandlerFullType, StringComparer.Ordinal)
            .ThenBy(h => h.MessageFullType, StringComparer.Ordinal)
            .ToArray();

        return new CombinedGenerationModel(
            assemblyName,
            new EquatableArray<ServiceModel>(sortedServices),
            new EquatableArray<ErrorContractModel>(errorDict.Values.ToArray()),
            new EquatableArray<EventContractModel>(eventDict.Values.ToArray()),
            new EquatableArray<MediatorHandlerModel>(handlers));
    }
}
