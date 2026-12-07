using System.Globalization;
using System.Text.RegularExpressions;
using Cails.Generators.Models;

namespace Cails.Generators.Analysis;

internal static class DtoCollisionResolver
{
    public static (CombinedGenerationModel Model, IReadOnlyList<(string Key, string ExistingKey, string RawName, string Disambiguated)> Collisions) Resolve(
        CombinedGenerationModel model)
    {
        var dtoByKey = new SortedDictionary<string, DtoTypeModel>(StringComparer.Ordinal);
        foreach (var s in model.Services) { foreach (var d in s.Dtos) { dtoByKey[d.Key] = d; } }
        foreach (var e in model.Errors) { foreach (var d in e.Dtos) { dtoByKey[d.Key] = d; } }
        foreach (var ev in model.Events) { foreach (var d in ev.Dtos) { dtoByKey[d.Key] = d; } }

        var keyByTsName = new Dictionary<string, string>(StringComparer.Ordinal);
        var renameByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        var collisions = new List<(string Key, string ExistingKey, string RawName, string Disambiguated)>();

        foreach (var dto in dtoByKey.Values)
        {
            if (keyByTsName.TryGetValue(dto.TsName, out var existingKey) && !string.Equals(existingKey, dto.Key, StringComparison.Ordinal))
            {
                var baseName = BuildDisambiguatedFromGlobalKey(dto.Key, dto.TsName);
                var unique = baseName;
                var suffix = 2;
                while (keyByTsName.ContainsKey(unique)) { unique = baseName + suffix.ToString(CultureInfo.InvariantCulture); suffix++; }
                keyByTsName[unique] = dto.Key;
                renameByKey[dto.Key] = unique;
                collisions.Add((dto.Key, existingKey, dto.TsName, unique));
            }
            else
            {
                keyByTsName[dto.TsName] = dto.Key;
            }
        }

        if (renameByKey.Count == 0) { return (model, collisions); }

        var newServices = model.Services.Select(s => RewriteService(s, renameByKey)).ToArray();
        var newErrors = model.Errors.Select(e => RewriteError(e, renameByKey)).ToArray();
        var newEvents = model.Events.Select(ev => RewriteEvent(ev, renameByKey)).ToArray();
        var updated = new CombinedGenerationModel(
            model.AssemblyName,
            new EquatableArray<ServiceModel>(newServices),
            new EquatableArray<ErrorContractModel>(newErrors),
            new EquatableArray<EventContractModel>(newEvents),
            model.MediatorHandlers);
        return (updated, collisions);
    }

    private static Dictionary<string, string> LocalRenameMap(EquatableArray<DtoTypeModel> dtos, Dictionary<string, string> globalRenames)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var d in dtos) { if (globalRenames.TryGetValue(d.Key, out var next)) { map[d.TsName] = next; } }
        return map;
    }

    private static ServiceModel RewriteService(ServiceModel svc, Dictionary<string, string> globalRenames)
    {
        var local = LocalRenameMap(svc.Dtos, globalRenames);
        if (local.Count == 0) { return svc; }
        var dtos = svc.Dtos.Select(d => RewriteDto(d, globalRenames, local)).ToArray();
        var methods = svc.Methods.Select(m => new MethodModel(
            m.CSharpName, m.ExposedName, m.TsMethodName, m.ReturnKind,
            m.ReturnType is null ? null : RewriteUsage(m.ReturnType, local),
            new EquatableArray<ParameterModel>(m.Parameters.Select(p => new ParameterModel(
                p.Name, p.TsName, RewriteUsage(p.Type, local), p.SpecialKind, p.HasDefault, p.CSharpDefaultExpr, p.DocSummary, p.FieldTag)).ToArray()),
            m.DocSummary)).ToArray();
        return new ServiceModel(svc.CSharpFullType, svc.ServiceName, new EquatableArray<MethodModel>(methods), new EquatableArray<DtoTypeModel>(dtos), svc.StjTypes, svc.Diagnostics, svc.DocSummary);
    }

    private static ErrorContractModel RewriteError(ErrorContractModel err, Dictionary<string, string> globalRenames)
    {
        var local = LocalRenameMap(err.Dtos, globalRenames);
        if (local.Count == 0) { return err; }
        return new ErrorContractModel(
            err.Code, err.ExceptionTypeName, err.DetailsType is null ? null : RewriteUsage(err.DetailsType, local),
            new EquatableArray<DtoTypeModel>(err.Dtos.Select(d => RewriteDto(d, globalRenames, local)).ToArray()),
            err.StjTypes, err.DocSummary);
    }

    private static EventContractModel RewriteEvent(EventContractModel ev, Dictionary<string, string> globalRenames)
    {
        var local = LocalRenameMap(ev.Dtos, globalRenames);
        if (local.Count == 0) { return ev; }
        return new EventContractModel(
            ev.EventName, ev.PascalAlias, RewriteUsage(ev.PayloadType, local),
            new EquatableArray<DtoTypeModel>(ev.Dtos.Select(d => RewriteDto(d, globalRenames, local)).ToArray()),
            ev.StjTypes, ev.DocSummary, ev.IsMediatorNotification);
    }

    private static DtoTypeModel RewriteDto(DtoTypeModel d, Dictionary<string, string> globalRenames, Dictionary<string, string> local)
    {
        var nextName = globalRenames.TryGetValue(d.Key, out var n) ? n : d.TsName;
        var props = d.Properties.Select(p => new DtoPropertyModel(p.CSharpName, p.JsonName, RewriteUsage(p.Type, local), p.IsOptional, p.DocSummary)).ToArray();
        var variants = d.Variants.Select(v => new PolymorphicVariantModel(
            v.TagValue, globalRenames.TryGetValue(v.VariantCSharpType, out var vn) ? vn : v.VariantTsName, v.VariantCSharpType)).ToArray();
        return new DtoTypeModel(d.Key, nextName, d.TypeParameters, d.ShapeKind, d.IsStringEnum, new EquatableArray<DtoPropertyModel>(props), d.EnumMembers, d.DiscriminatorProp, d.DiscriminatorTag, new EquatableArray<PolymorphicVariantModel>(variants), d.DocSummary);
    }

    private static TypeUsageModel RewriteUsage(TypeUsageModel u, Dictionary<string, string> local)
    {
        var ts = u.TsType;
        var refs = new List<string>(u.ReferencedTsNames.Length);
        var changed = false;
        foreach (var r in u.ReferencedTsNames)
        {
            if (local.TryGetValue(r, out var next))
            {
                refs.Add(next);
                ts = Regex.Replace(ts, $@"\b{Regex.Escape(r)}\b", next);
                changed = true;
            }
            else { refs.Add(r); }
        }

        return changed
            ? new TypeUsageModel(u.CSharpType, u.StjTargetType, u.JsonTypePropertyName, ts, u.IsNullable, u.IsByteBuffer, u.IsReadOnlyMemoryByte, u.IsInt64AsString, new EquatableArray<string>(refs.ToArray()), u.ExtraStjTypes, u.IsPolymorphicUnion)
            : u;
    }

    private static string BuildDisambiguatedFromGlobalKey(string globalKey, string fallback)
    {
        var clean = globalKey.StartsWith("global::", StringComparison.Ordinal) ? globalKey.Substring(8) : globalKey;
        var genericIdx = clean.IndexOf('<');
        if (genericIdx >= 0) { clean = clean.Substring(0, genericIdx); }
        var segments = clean.Split(['.'], StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 0 ? string.Concat(segments.Select(NamingConventions.ToPascalIdentifier)) : fallback;
    }
}
