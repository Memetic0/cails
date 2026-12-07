using System.Globalization;
using Cails.Generators.Diagnostics.Types;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal sealed class DtoGraphCollector
{
    private readonly HashSet<string> _visited = new(StringComparer.Ordinal);
    private readonly HashSet<string> _invalid = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tsNameByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _keyByTsName = new(StringComparer.Ordinal);
    private readonly List<DtoTypeModel> _models = new();
    private readonly SortedSet<string> _extraStjTypes = new(StringComparer.Ordinal);
    private readonly Compilation? _compilation;
    private readonly List<DiagnosticReportInfo>? _diagnostics;
    private readonly CancellationToken _ct;

    public DtoGraphCollector(Compilation? compilation = null, List<DiagnosticReportInfo>? diagnostics = null, CancellationToken ct = default)
    {
        _compilation = compilation; _diagnostics = diagnostics; _ct = ct;
    }

    public IReadOnlyList<DtoTypeModel> Models => _models;
    public IReadOnlyCollection<string> ExtraStjTypes => _extraStjTypes;

    public string? Collect(INamedTypeSymbol named)
    {
        var definition = named.IsGenericType ? named.OriginalDefinition : named;
        var key = definition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        if (!_visited.Add(key)) { return _invalid.Contains(key) ? null : (_tsNameByKey.TryGetValue(key, out var existing) ? existing : definition.Name); }

        var tsName = ReserveTsName(definition, key);
        if (definition.TypeKind == TypeKind.Enum) { CollectEnum(definition, key, tsName); return tsName; }
        if (definition.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface)) { _invalid.Add(key); return null; }

        var (polymorphicAttr, derivedAttrs) = PolymorphicAttributeInspector.GetDirectPolymorphicAttributes(definition);
        if (polymorphicAttr is not null || derivedAttrs.Count > 0) { CollectPolymorphicUnion(definition, key, tsName, polymorphicAttr, derivedAttrs); return tsName; }

        var (discProp, discTag) = PolymorphicAttributeInspector.FindInheritedDiscriminator(definition);
        if (!CollectObject(definition, key, tsName, discProp, discTag)) { _invalid.Add(key); return null; }
        return tsName;
    }

    private string ReserveTsName(INamedTypeSymbol definition, string key)
    {
        var candidate = definition.Name;
        if (_keyByTsName.TryGetValue(candidate, out var ownerKey) && !string.Equals(ownerKey, key, StringComparison.Ordinal))
        {
            var disambiguated = BuildDisambiguatedName(definition);
            var suffix = 2;
            var unique = disambiguated;
            while (_keyByTsName.ContainsKey(unique)) { unique = disambiguated + suffix.ToString(CultureInfo.InvariantCulture); suffix++; }
            if (_diagnostics is not null) { DiagnosticReportInfo.TryAdd(_diagnostics, _compilation, "CAILS006", definition.Locations.FirstOrDefault(), [key, ownerKey, candidate, unique], _ct); }

            candidate = unique;
        }

        _tsNameByKey[key] = candidate;
        _keyByTsName[candidate] = key;
        return candidate;
    }

    private static string BuildDisambiguatedName(INamedTypeSymbol sym)
    {
        var parts = new List<string>();
        for (var ns = sym.ContainingNamespace; ns is not null && !ns.IsGlobalNamespace; ns = ns.ContainingNamespace)
        {
            parts.Add(NamingConventions.ToPascalIdentifier(ns.Name));
        }

        parts.Reverse();
        parts.Add(sym.Name);
        return string.Concat(parts);
    }

    private void CollectEnum(INamedTypeSymbol enumSym, string key, string tsName)
    {
        var isStringEnum = enumSym.GetAttributes().Any(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonConverterAttribute, StringComparison.Ordinal)
            && a.ConstructorArguments.Length > 0 && a.ConstructorArguments[0].Value is INamedTypeSymbol conv
            && conv.Name.IndexOf("JsonStringEnumConverter", StringComparison.Ordinal) >= 0);

        var members = new List<EnumMemberModel>();
        foreach (var member in enumSym.GetMembers().OfType<IFieldSymbol>())
        {
            if (!member.IsConst || !member.HasConstantValue) { continue; }
            var numVal = Convert.ToString(member.ConstantValue, CultureInfo.InvariantCulture) ?? "0";
            members.Add(new EnumMemberModel(member.Name, numVal, member.Name, XmlDocExtractor.ExtractSummary(member)));
        }

        _models.Add(new DtoTypeModel(
            key, tsName, EquatableArray<string>.Empty, DtoShapeKind.Enum, isStringEnum,
            EquatableArray<DtoPropertyModel>.Empty, new EquatableArray<EnumMemberModel>(members.ToArray()),
            null, null, EquatableArray<PolymorphicVariantModel>.Empty, XmlDocExtractor.ExtractSummary(enumSym)));
    }

    private void CollectPolymorphicUnion(
        INamedTypeSymbol baseSym, string key, string tsName, AttributeData? polyAttr, List<AttributeData> derivedAttrs)
    {
        var discProp = PolymorphicAttributeInspector.GetDiscriminatorPropertyName(polyAttr);
        var variants = new List<PolymorphicVariantModel>();
        foreach (var attr in derivedAttrs)
        {
            if (attr.ConstructorArguments.Length == 0 || attr.ConstructorArguments[0].Value is not INamedTypeSymbol subType) { continue; }
            var tag = attr.ConstructorArguments.Length > 1 && attr.ConstructorArguments[1].Value is not null
                ? Convert.ToString(attr.ConstructorArguments[1].Value, CultureInfo.InvariantCulture) ?? subType.Name
                : subType.Name;

            var subKey = subType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            _extraStjTypes.Add(subKey);
            var subTsName = _visited.Add(subKey)
                ? CollectDerivedVariant(subType, subKey, discProp, tag)
                : (_tsNameByKey.TryGetValue(subKey, out var existing) ? existing : subType.Name);
            variants.Add(new PolymorphicVariantModel(tag, subTsName, subKey));
        }

        _models.Add(new DtoTypeModel(
            key, tsName, EquatableArray<string>.Empty, DtoShapeKind.PolymorphicUnion, false,
            EquatableArray<DtoPropertyModel>.Empty, EquatableArray<EnumMemberModel>.Empty,
            discProp, null, new EquatableArray<PolymorphicVariantModel>(variants.ToArray()),
            XmlDocExtractor.ExtractSummary(baseSym)));
    }

    private string CollectDerivedVariant(INamedTypeSymbol subType, string subKey, string discProp, string tag)
    {
        var subTsName = ReserveTsName(subType, subKey);
        CollectObject(subType, subKey, subTsName, discProp, tag);
        return subTsName;
    }

    private bool CollectObject(INamedTypeSymbol typeSym, string key, string tsName, string? discriminatorProp, string? discriminatorTag)
    {
        var optionalCtorParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ctor in typeSym.InstanceConstructors) { foreach (var p in ctor.Parameters) { if (p.HasExplicitDefaultValue) { optionalCtorParams.Add(p.Name); } } }

        var props = new List<DtoPropertyModel>();
        var seenPropNames = new HashSet<string>(StringComparer.Ordinal);
        for (var curr = typeSym; curr is not null && curr.SpecialType != SpecialType.System_Object; curr = curr.BaseType)
        {
            foreach (var prop in curr.GetMembers().OfType<IPropertySymbol>())
            {
                if (prop.IsStatic || prop.IsIndexer || prop.DeclaredAccessibility != Accessibility.Public || prop.GetMethod is null) { continue; }
                if (!seenPropNames.Add(prop.Name) || HasAttribute(prop, WellKnownMetadataNames.JsonIgnoreAttribute)) { continue; }
                var mapped = TypeMapper.MapType(prop.Type, HasAttribute(prop, WellKnownMetadataNames.CailsInt64AsStringAttribute), allowTypeParameters: true, this);
                if (mapped is null) { return false; }
                props.Add(new DtoPropertyModel(prop.Name, GetJsonPropertyName(prop) ?? NamingConventions.ToCamelCase(prop.Name), mapped, optionalCtorParams.Contains(prop.Name), XmlDocExtractor.ExtractSummary(prop)));
            }
        }

        var typeParams = typeSym.TypeParameters.Select(tp => tp.Name).ToArray();
        _models.Add(new DtoTypeModel(
            key, tsName, new EquatableArray<string>(typeParams), DtoShapeKind.Object, false,
            new EquatableArray<DtoPropertyModel>(props.ToArray()), EquatableArray<EnumMemberModel>.Empty,
            discriminatorProp, discriminatorTag, EquatableArray<PolymorphicVariantModel>.Empty, XmlDocExtractor.ExtractSummary(typeSym)));
        return true;
    }

    private static bool HasAttribute(ISymbol symbol, string metadataName)
    {
        var attrs = symbol.GetAttributes();
        if (attrs.IsEmpty) { return false; }
        var shortName = metadataName.Substring(metadataName.LastIndexOf('.') + 1);
        return attrs.Any(a => a.AttributeClass?.Name == shortName && string.Equals(a.AttributeClass.ToDisplayString(), metadataName, StringComparison.Ordinal));
    }

    private static string? GetJsonPropertyName(IPropertySymbol prop)
    {
        var attr = prop.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == "JsonPropertyNameAttribute" && string.Equals(a.AttributeClass.ToDisplayString(), WellKnownMetadataNames.JsonPropertyNameAttribute, StringComparison.Ordinal));
        return attr is not null && attr.ConstructorArguments.Length > 0 ? attr.ConstructorArguments[0].Value as string : null;
    }
}
