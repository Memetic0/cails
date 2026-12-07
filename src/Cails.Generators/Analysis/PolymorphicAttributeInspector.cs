using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class PolymorphicAttributeInspector
{
    public static (AttributeData? PolyAttr, List<AttributeData> DerivedAttrs) GetDirectPolymorphicAttributes(INamedTypeSymbol type)
    {
        AttributeData? polyAttr = null;
        var derivedAttrs = new List<AttributeData>();
        foreach (var attr in type.GetAttributes())
        {
            var full = attr.AttributeClass?.ToDisplayString();
            if (string.Equals(full, WellKnownMetadataNames.JsonPolymorphicAttribute, StringComparison.Ordinal)) { polyAttr = attr; }
            else if (string.Equals(full, WellKnownMetadataNames.JsonDerivedTypeAttribute, StringComparison.Ordinal)) { derivedAttrs.Add(attr); }
        }

        return (polyAttr, derivedAttrs);
    }

    public static string GetDiscriminatorPropertyName(AttributeData? polyAttr)
    {
        if (polyAttr is not null)
        {
            foreach (var kv in polyAttr.NamedArguments)
            {
                if (kv.Key == "TypeDiscriminatorPropertyName" && kv.Value.Value is string s && !string.IsNullOrWhiteSpace(s))
                {
                    return s;
                }
            }
        }

        return "$type";
    }

    public static (string? DiscProp, string? DiscTag) FindInheritedDiscriminator(INamedTypeSymbol derivedType)
    {
        for (var curr = derivedType.BaseType; curr is not null && curr.SpecialType != SpecialType.System_Object; curr = curr.BaseType)
        {
            var (polyAttr, derivedAttrs) = GetDirectPolymorphicAttributes(curr);
            if (polyAttr is null && derivedAttrs.Count == 0) { continue; }
            var discProp = GetDiscriminatorPropertyName(polyAttr);
            foreach (var attr in derivedAttrs)
            {
                if (attr.ConstructorArguments.Length > 0
                    && attr.ConstructorArguments[0].Value is INamedTypeSymbol subType
                    && SymbolEqualityComparer.Default.Equals(subType, derivedType))
                {
                    var tag = attr.ConstructorArguments.Length > 1 && attr.ConstructorArguments[1].Value is not null
                        ? Convert.ToString(attr.ConstructorArguments[1].Value, CultureInfo.InvariantCulture) ?? derivedType.Name
                        : derivedType.Name;
                    return (discProp, tag);
                }
            }
        }

        return (null, null);
    }
}
