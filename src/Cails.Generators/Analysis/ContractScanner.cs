using Cails.Generators.Models;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class ContractScanner
{
    public static ErrorContractModel? ExtractError(INamedTypeSymbol type)
    {
        var attr = type.GetAttributes().FirstOrDefault(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsErrorCodeAttribute, StringComparison.Ordinal));
        if (attr is null || attr.ConstructorArguments.Length == 0 || attr.ConstructorArguments[0].Value is not string code || string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var collector = new DtoGraphCollector();
        var stjCollector = new StjDescriptorCollector();
        var detailsProp = type.GetMembers("Details").OfType<IPropertySymbol>()
            .FirstOrDefault(p => p.Type.SpecialType != SpecialType.System_Object);
        var detailsType = detailsProp is not null
            ? TypeMapper.MapType(detailsProp.Type, false, allowTypeParameters: false, collector)
            : null;
        if (detailsProp is not null && detailsType is not null)
        {
            stjCollector.Collect(detailsProp.Type);
        }

        return new ErrorContractModel(
            code,
            type.Name,
            detailsType,
            new EquatableArray<DtoTypeModel>(collector.Models.ToArray()),
            new EquatableArray<StjTypeDescriptorModel>(stjCollector.Descriptors.OrderBy(d => d.PropName, StringComparer.Ordinal).ToArray()),
            XmlDocExtractor.ExtractSummary(type));
    }

    public static EventContractModel? ExtractEvent(INamedTypeSymbol type)
    {
        var attr = type.GetAttributes().FirstOrDefault(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsEventAttribute, StringComparison.Ordinal));
        if (attr is null || attr.ConstructorArguments.Length == 0 || attr.ConstructorArguments[0].Value is not string eventName || string.IsNullOrWhiteSpace(eventName))
        {
            return null;
        }

        var collector = new DtoGraphCollector();
        var stjCollector = new StjDescriptorCollector();
        var payloadType = TypeMapper.MapType(type, false, allowTypeParameters: false, collector);
        if (payloadType is null)
        {
            return null;
        }

        stjCollector.Collect(type);
        return new EventContractModel(
            eventName,
            NamingConventions.ToPascalIdentifier(eventName),
            payloadType,
            new EquatableArray<DtoTypeModel>(collector.Models.ToArray()),
            new EquatableArray<StjTypeDescriptorModel>(stjCollector.Descriptors.OrderBy(d => d.PropName, StringComparer.Ordinal).ToArray()),
            XmlDocExtractor.ExtractSummary(type),
            MediatorHandlerScanner.ImplementsINotification(type));
    }

    public static CombinedGenerationModel ScanFullCompilation(Compilation compilation, CancellationToken ct)
    {
        var services = new List<ServiceModel>();
        var errors = new List<ErrorContractModel>();
        var events = new List<EventContractModel>();
        var handlers = new List<MediatorHandlerModel>();
        var seenErrors = new HashSet<string>(StringComparer.Ordinal);
        var seenEvents = new HashSet<string>(StringComparer.Ordinal);

        ScanCurrentAssembly(compilation.Assembly.GlobalNamespace, services, errors, events, handlers, seenErrors, seenEvents, ct);
        var referenced = ReferencedAssemblyScanner.Scan(compilation, ct);
        foreach (var err in referenced.Errors) { if (seenErrors.Add(err.Code)) { errors.Add(err); } }
        foreach (var ev in referenced.Events) { if (seenEvents.Add(ev.EventName)) { events.Add(ev); } }

        services.Sort((a, b) => string.CompareOrdinal(a.ServiceName, b.ServiceName));
        errors.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
        events.Sort((a, b) => string.CompareOrdinal(a.EventName, b.EventName));
        handlers.Sort((a, b) => string.CompareOrdinal(a.HandlerFullType, b.HandlerFullType));

        return new CombinedGenerationModel(
            compilation.AssemblyName ?? "CailsApp",
            new EquatableArray<ServiceModel>(services.ToArray()),
            new EquatableArray<ErrorContractModel>(errors.ToArray()),
            new EquatableArray<EventContractModel>(events.ToArray()),
            new EquatableArray<MediatorHandlerModel>(handlers.ToArray()));
    }

    private static void ScanCurrentAssembly(
        INamespaceSymbol ns,
        List<ServiceModel> services,
        List<ErrorContractModel> errors,
        List<EventContractModel> events,
        List<MediatorHandlerModel> handlers,
        HashSet<string> seenErrors,
        HashSet<string> seenEvents,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        foreach (var type in ns.GetTypeMembers())
        {
            if (type.GetAttributes().Any(a => string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsServiceAttribute, StringComparison.Ordinal)))
            {
                services.Add(ServiceExtractor.Extract(null, type, ct));
            }

            if (ExtractError(type) is { } err && seenErrors.Add(err.Code)) { errors.Add(err); }
            if (ExtractEvent(type) is { } ev && seenEvents.Add(ev.EventName)) { events.Add(ev); }
            var foundHandlers = MediatorHandlerScanner.ExtractFromType(type);
            if (foundHandlers.Length > 0) { handlers.AddRange(foundHandlers); }
        }

        foreach (var child in ns.GetNamespaceMembers())
        {
            ScanCurrentAssembly(child, services, errors, events, handlers, seenErrors, seenEvents, ct);
        }
    }
}
