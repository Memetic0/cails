using System.Globalization;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal sealed class DtoGraphCollector
{
    private readonly HashSet<string> _visited = new(StringComparer.Ordinal);
    private readonly HashSet<string> _invalid = new(StringComparer.Ordinal);
    private readonly List<DtoTypeModel> _models = new();
    private readonly SortedSet<string> _extraStjTypes = new(StringComparer.Ordinal);

    public IReadOnlyList<DtoTypeModel> Models => _models;
    public IReadOnlyCollection<string> ExtraStjTypes => _extraStjTypes;

    public string? Collect(INamedTypeSymbol named)
    {
        var definition = named.IsGenericType ? named.OriginalDefinition : named;
        var key = definition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var tsName = definition.Name;

        if (!_visited.Add(key))
        {
            return _invalid.Contains(key) ? null : tsName;
        }

        if (definition.TypeKind == TypeKind.Enum) { CollectEnum(definition, key, tsName); return tsName; }
        if (definition.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface)) { _invalid.Add(key); return null; }

        var polymorphicAttr = definition.GetAttributes().FirstOrDefault(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonPolymorphicAttribute, StringComparison.Ordinal));
        var derivedAttrs = definition.GetAttributes().Where(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonDerivedTypeAttribute, StringComparison.Ordinal)).ToList();

        if (polymorphicAttr is not null || derivedAttrs.Count > 0)
        {
            CollectPolymorphicUnion(definition, key, tsName, polymorphicAttr, derivedAttrs);
            return tsName;
        }

        if (!CollectObject(definition, key, tsName, discriminatorProp: null, discriminatorTag: null)) { _invalid.Add(key); return null; }
        return tsName;
    }

    private void CollectEnum(INamedTypeSymbol enumSym, string key, string tsName)
    {
        var isStringEnum = enumSym.GetAttributes().Any(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonConverterAttribute, StringComparison.Ordinal)
            && a.ConstructorArguments.Length > 0
            && a.ConstructorArguments[0].Value is INamedTypeSymbol conv
            && conv.Name.IndexOf("JsonStringEnumConverter", StringComparison.Ordinal) >= 0);

        var members = new List<EnumMemberModel>();
        foreach (var member in enumSym.GetMembers().OfType<IFieldSymbol>())
        {
            if (!member.IsConst || member.HasConstantValue == false) { continue; }
            var numVal = Convert.ToString(member.ConstantValue, CultureInfo.InvariantCulture) ?? "0";
            members.Add(new EnumMemberModel(member.Name, numVal, member.Name, XmlDocExtractor.ExtractSummary(member)));
        }

        _models.Add(new DtoTypeModel(
            key, tsName, EquatableArray<string>.Empty, DtoShapeKind.Enum, isStringEnum,
            EquatableArray<DtoPropertyModel>.Empty, new EquatableArray<EnumMemberModel>(members.ToArray()),
            null, null, EquatableArray<PolymorphicVariantModel>.Empty, XmlDocExtractor.ExtractSummary(enumSym)));
    }

    private void CollectPolymorphicUnion(
        INamedTypeSymbol baseSym,
        string key,
        string tsName,
        AttributeData? polyAttr,
        List<AttributeData> derivedAttrs)
    {
        var discProp = "$type";
        if (polyAttr is not null)
        {
            foreach (var kv in polyAttr.NamedArguments)
            {
                if (kv.Key == "TypeDiscriminatorPropertyName" && kv.Value.Value is string s && !string.IsNullOrWhiteSpace(s))
                {
                    discProp = s;
                }
            }
        }

        var variants = new List<PolymorphicVariantModel>();
        foreach (var attr in derivedAttrs)
        {
            if (attr.ConstructorArguments.Length == 0 || attr.ConstructorArguments[0].Value is not INamedTypeSymbol subType)
            {
                continue;
            }

            var tag = attr.ConstructorArguments.Length > 1 && attr.ConstructorArguments[1].Value is not null
                ? Convert.ToString(attr.ConstructorArguments[1].Value, CultureInfo.InvariantCulture) ?? subType.Name
                : subType.Name;

            var subKey = subType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            _extraStjTypes.Add(subKey);
            if (_visited.Add(subKey))
            {
                CollectObject(subType, subKey, subType.Name, discProp, tag);
            }

            variants.Add(new PolymorphicVariantModel(tag, subType.Name, subKey));
        }

        _models.Add(new DtoTypeModel(
            key, tsName, EquatableArray<string>.Empty, DtoShapeKind.PolymorphicUnion, false,
            EquatableArray<DtoPropertyModel>.Empty, EquatableArray<EnumMemberModel>.Empty,
            discProp, null, new EquatableArray<PolymorphicVariantModel>(variants.ToArray()),
            XmlDocExtractor.ExtractSummary(baseSym)));
    }

    private bool CollectObject(INamedTypeSymbol typeSym, string key, string tsName, string? discriminatorProp, string? discriminatorTag)
    {
        var optionalCtorParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ctor in typeSym.InstanceConstructors)
        {
            foreach (var p in ctor.Parameters) { if (p.HasExplicitDefaultValue) { optionalCtorParams.Add(p.Name); } }
        }

        var props = new List<DtoPropertyModel>();
        var seenPropNames = new HashSet<string>(StringComparer.Ordinal);
        for (var curr = typeSym; curr is not null && curr.SpecialType != SpecialType.System_Object; curr = curr.BaseType)
        {
            foreach (var prop in curr.GetMembers().OfType<IPropertySymbol>())
            {
                if (prop.IsStatic || prop.IsIndexer || prop.DeclaredAccessibility != Accessibility.Public || prop.GetMethod is null) { continue; }
                if (!seenPropNames.Add(prop.Name)) { continue; }
                if (HasAttribute(prop, WellKnownMetadataNames.JsonIgnoreAttribute)) { continue; }

                var int64Str = HasAttribute(prop, WellKnownMetadataNames.CailsInt64AsStringAttribute);
                var mapped = TypeMapper.MapType(prop.Type, int64Str, allowTypeParameters: true, this);
                if (mapped is null) { return false; }

                var jsonName = GetJsonPropertyName(prop) ?? NamingConventions.ToCamelCase(prop.Name);
                props.Add(new DtoPropertyModel(prop.Name, jsonName, mapped, optionalCtorParams.Contains(prop.Name), XmlDocExtractor.ExtractSummary(prop)));
            }
        }

        var typeParams = typeSym.TypeParameters.Select(tp => tp.Name).ToArray();
        _models.Add(new DtoTypeModel(
            key, tsName, new EquatableArray<string>(typeParams), DtoShapeKind.Object, false,
            new EquatableArray<DtoPropertyModel>(props.ToArray()), EquatableArray<EnumMemberModel>.Empty,
            discriminatorProp, discriminatorTag, EquatableArray<PolymorphicVariantModel>.Empty,
            XmlDocExtractor.ExtractSummary(typeSym)));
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
        var attrs = prop.GetAttributes();
        if (attrs.IsEmpty) { return null; }
        var attr = attrs.FirstOrDefault(a => a.AttributeClass?.Name == "JsonPropertyNameAttribute" && string.Equals(a.AttributeClass.ToDisplayString(), WellKnownMetadataNames.JsonPropertyNameAttribute, StringComparison.Ordinal));
        return attr is not null && attr.ConstructorArguments.Length > 0 ? attr.ConstructorArguments[0].Value as string : null;
    }
}
