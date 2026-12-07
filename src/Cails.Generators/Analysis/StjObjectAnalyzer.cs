using System.Globalization;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class StjObjectAnalyzer
{
    private static readonly SymbolDisplayFormat GlobalFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.None);

    public static StjTypeDescriptorModel BuildPolymorphicUnion(
        INamedTypeSymbol baseSym,
        string propName,
        string csClosed,
        AttributeData? polyAttr,
        List<AttributeData> derivedAttrs,
        StjDescriptorCollector collector)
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

            var subPropName = collector.CollectObjectWithDiscriminator(subType, discProp, tag);
            var subCs = subType.ToDisplayString(GlobalFormat);
            variants.Add(new PolymorphicVariantModel(tag, subPropName, subCs));
        }

        return new StjTypeDescriptorModel(
            propName, csClosed, StjTypeKind.PolymorphicUnion, string.Empty, string.Empty, string.Empty, string.Empty,
            discProp, null, EquatableArray<StjCtorParamModel>.Empty, EquatableArray<StjObjectPropModel>.Empty,
            new EquatableArray<PolymorphicVariantModel>(variants.ToArray()));
    }

    public static StjTypeDescriptorModel BuildObject(
        INamedTypeSymbol typeSym,
        string propName,
        string csClosed,
        string? discProp,
        string? discTag,
        StjDescriptorCollector collector)
    {
        var rawProps = new List<(IPropertySymbol Symbol, string JsonName, string TypePropName, string CSharpType)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var curr = typeSym; curr is not null && curr.SpecialType != SpecialType.System_Object; curr = curr.BaseType)
        {
            foreach (var p in curr.GetMembers().OfType<IPropertySymbol>())
            {
                if (p.IsStatic || p.IsIndexer || p.DeclaredAccessibility != Accessibility.Public || p.GetMethod is null) { continue; }
                if (!seen.Add(p.Name)) { continue; }
                var attrs = p.GetAttributes();
                if (!attrs.IsEmpty && attrs.Any(a => a.AttributeClass?.Name == "JsonIgnoreAttribute" && string.Equals(a.AttributeClass.ToDisplayString(), WellKnownMetadataNames.JsonIgnoreAttribute, StringComparison.Ordinal)))
                {
                    continue;
                }

                var childProp = collector.Collect(p.Type);
                if (string.IsNullOrEmpty(childProp)) { continue; }

                var jsonName = GetJsonPropertyName(p) ?? NamingConventions.ToCamelCase(p.Name);
                var pCs = FormatTypeWithNullability(p.Type);
                rawProps.Add((p, jsonName, childProp, pCs));
            }
        }

        var propByName = rawProps.ToDictionary(x => x.Symbol.Name, x => x, StringComparer.OrdinalIgnoreCase);
        var chosenCtor = SelectConstructor(typeSym, propByName);
        var ctorParams = new List<StjCtorParamModel>();
        var matchedPropNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (chosenCtor is not null)
        {
            foreach (var cp in chosenCtor.Parameters)
            {
                var pTypeProp = collector.Collect(cp.Type);
                var jsonName = propByName.TryGetValue(cp.Name, out var mp) ? mp.JsonName : NamingConventions.ToCamelCase(cp.Name);
                if (mp.Symbol is not null) { matchedPropNames.Add(mp.Symbol.Name); }
                var defExpr = cp.HasExplicitDefaultValue ? NamingConventions.FormatCSharpDefaultLiteral(cp) : "default!";
                ctorParams.Add(new StjCtorParamModel(jsonName, FormatTypeWithNullability(cp.Type), pTypeProp, defExpr, collector.IsPolymorphicProp(pTypeProp)));
            }
        }

        var objProps = new List<StjObjectPropModel>(rawProps.Count);
        var propSymbols = rawProps.Select(static rp => (ISymbol)rp.Symbol).ToList();
        var propTags = FieldTagAllocator.Allocate(
            propSymbols, typeSym.Name, collector.Compilation, collector.Diagnostics, reserveNullSentinelRange: false, collector.CancellationToken);
        for (var i = 0; i < rawProps.Count; i++)
        {
            var rp = rawProps[i];
            var matched = matchedPropNames.Contains(rp.Symbol.Name);
            var hasPublicSetter = rp.Symbol.SetMethod is { DeclaredAccessibility: Accessibility.Public };
            var isInitOnly = !matched && hasPublicSetter && rp.Symbol.SetMethod!.IsInitOnly;
            var isRequired = rp.Symbol.IsRequired;
            var settable = !matched && hasPublicSetter && !isInitOnly;
            var int64Str = rp.Symbol.GetAttributes().Any(a =>
                string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.CailsInt64AsStringAttribute, StringComparison.Ordinal));
            objProps.Add(new StjObjectPropModel(
                rp.Symbol.Name, rp.JsonName, rp.CSharpType, rp.TypePropName,
                settable, matched, collector.IsPolymorphicProp(rp.TypePropName), propTags[i], int64Str, isInitOnly, isRequired));
        }

        return new StjTypeDescriptorModel(
            propName, csClosed, StjTypeKind.Object, string.Empty, string.Empty, string.Empty, string.Empty,
            discProp, discTag, new EquatableArray<StjCtorParamModel>(ctorParams.ToArray()),
            new EquatableArray<StjObjectPropModel>(objProps.ToArray()), EquatableArray<PolymorphicVariantModel>.Empty);
    }

    private static IMethodSymbol? SelectConstructor(
        INamedTypeSymbol typeSym,
        Dictionary<string, (IPropertySymbol Symbol, string JsonName, string TypePropName, string CSharpType)> propByName)
    {
        var ctors = typeSym.InstanceConstructors
            .Where(c => c.DeclaredAccessibility == Accessibility.Public && !c.IsImplicitlyDeclared || (typeSym.IsValueType && c.Parameters.Length == 0))
            .ToList();

        var explicitJson = ctors.FirstOrDefault(c => c.GetAttributes().Any(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), "System.Text.Json.Serialization.JsonConstructorAttribute", StringComparison.Ordinal)));
        if (explicitJson is not null) { return explicitJson; }

        IMethodSymbol? best = null;
        foreach (var ctor in typeSym.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public))
        {
            var allMatch = ctor.Parameters.All(p => propByName.ContainsKey(p.Name));
            if (allMatch && (best is null || ctor.Parameters.Length > best.Parameters.Length))
            {
                best = ctor;
            }
        }

        return best;
    }

    private static string FormatTypeWithNullability(ITypeSymbol type)
    {
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && type is INamedTypeSymbol nt)
        {
            return nt.TypeArguments[0].ToDisplayString(GlobalFormat) + "?";
        }

        var core = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(GlobalFormat);
        return type.NullableAnnotation == NullableAnnotation.Annotated ? core + "?" : core;
    }

    private static string? GetJsonPropertyName(IPropertySymbol prop)
    {
        var attrs = prop.GetAttributes();
        if (attrs.IsEmpty) { return null; }
        var attr = attrs.FirstOrDefault(a =>
            a.AttributeClass?.Name == "JsonPropertyNameAttribute"
            && string.Equals(a.AttributeClass.ToDisplayString(), WellKnownMetadataNames.JsonPropertyNameAttribute, StringComparison.Ordinal));
        return attr is not null && attr.ConstructorArguments.Length > 0 ? attr.ConstructorArguments[0].Value as string : null;
    }
}
