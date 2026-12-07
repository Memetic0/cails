using Cails.Generators.Models;
using Cails.Generators.Models.Types;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal sealed class StjDescriptorCollector
{
    private static readonly SymbolDisplayFormat GlobalFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.None);

    private readonly Dictionary<string, StjTypeDescriptorModel> _descriptors = new(StringComparer.Ordinal);
    private readonly HashSet<string> _visiting = new(StringComparer.Ordinal);

    public IReadOnlyCollection<StjTypeDescriptorModel> Descriptors => _descriptors.Values;

    internal bool IsPolymorphicProp(string propName)
        => _descriptors.TryGetValue(propName, out var desc) && desc.Kind == StjTypeKind.PolymorphicUnion;

    public string Collect(ITypeSymbol type)
    {
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && type is INamedTypeSymbol nullableStruct)
        {
            var inner = nullableStruct.TypeArguments[0];
            var innerProp = Collect(inner);
            var innerCs = inner.ToDisplayString(GlobalFormat);
            var propName = innerProp + "_Nullable";
            if (!_descriptors.ContainsKey(propName))
            {
                _descriptors[propName] = new StjTypeDescriptorModel(
                    propName, innerCs + "?", StjTypeKind.NullableValue, string.Empty, innerProp, innerCs,
                    string.Empty, null, null, EquatableArray<StjCtorParamModel>.Empty,
                    EquatableArray<StjObjectPropModel>.Empty, EquatableArray<PolymorphicVariantModel>.Empty);
            }
            return propName;
        }
        var core = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        if (core is IArrayTypeSymbol byteArr && byteArr.ElementType.SpecialType == SpecialType.System_Byte)
        {
            RegisterScalar("Type_ByteArray", "global::System.Byte[]", "ByteArrayConverter");
            return "Type_ByteArray";
        }
        if (core is INamedTypeSymbol romNt && string.Equals(romNt.OriginalDefinition.ToDisplayString(), "System.ReadOnlyMemory<T>", StringComparison.Ordinal) && romNt.TypeArguments.Length == 1 && romNt.TypeArguments[0].SpecialType == SpecialType.System_Byte)
        {
            RegisterScalar("Type_ReadOnlyMemory_Byte", "global::System.ReadOnlyMemory<byte>", "ReadOnlyMemoryByteConverter");
            return "Type_ReadOnlyMemory_Byte";
        }
        var csClosed = core.ToDisplayString(GlobalFormat);
        if (ScalarTypeMapper.IsUnsupportedType(core, csClosed, false)) { return string.Empty; }
        var scalarConv = ScalarTypeMapper.GetStjConverterName(core, csClosed);
        if (scalarConv is not null)
        {
            var sp = NamingConventions.ToSafeTypePropertyName(csClosed);
            RegisterScalar(sp, csClosed, scalarConv);
            return sp;
        }

        if (core is IArrayTypeSymbol arr)
        {
            return CollectCollection(csClosed, arr.ElementType, "Array");
        }

        if (core is INamedTypeSymbol nt && nt.IsGenericType)
        {
            var orig = nt.OriginalDefinition.ToDisplayString();
            if (orig is "System.Collections.Generic.Dictionary<TKey, TValue>"
                or "System.Collections.Generic.IDictionary<TKey, TValue>"
                or "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>")
            {
                var valProp = Collect(nt.TypeArguments[1]);
                var valCs = FormatClosedType(nt.TypeArguments[1]);
                var dictProp = NamingConventions.ToSafeTypePropertyName(csClosed);
                if (!_descriptors.ContainsKey(dictProp))
                {
                    _descriptors[dictProp] = new StjTypeDescriptorModel(
                        dictProp, csClosed, StjTypeKind.StringDictionary, string.Empty, valProp, valCs,
                        "Dictionary", null, null, EquatableArray<StjCtorParamModel>.Empty,
                        EquatableArray<StjObjectPropModel>.Empty, EquatableArray<PolymorphicVariantModel>.Empty);
                }

                return dictProp;
            }

            if (orig is "System.Collections.Generic.List<T>" or "System.Collections.Generic.IList<T>"
                or "System.Collections.Generic.ICollection<T>")
            {
                return CollectCollection(csClosed, nt.TypeArguments[0], "List");
            }

            if (orig is "System.Collections.Generic.IReadOnlyList<T>" or "System.Collections.Generic.IReadOnlyCollection<T>"
                or "System.Collections.Generic.IEnumerable<T>")
            {
                return CollectCollection(csClosed, nt.TypeArguments[0], "Array");
            }

            if (orig == "System.Collections.Immutable.ImmutableArray<T>")
            {
                return CollectCollection(csClosed, nt.TypeArguments[0], "ImmutableArray");
            }
        }

        if (core is INamedTypeSymbol named)
        {
            var propName = NamingConventions.ToSafeTypePropertyName(csClosed);
            if (_descriptors.ContainsKey(propName) || !_visiting.Add(propName)) { return propName; }

            if (named.TypeKind == TypeKind.Enum)
            {
                var isStr = named.GetAttributes().Any(a =>
                    string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonConverterAttribute, StringComparison.Ordinal)
                    && a.ConstructorArguments.Length > 0
                    && a.ConstructorArguments[0].Value is INamedTypeSymbol conv
                    && conv.Name.IndexOf("JsonStringEnumConverter", StringComparison.Ordinal) >= 0);
                _descriptors[propName] = new StjTypeDescriptorModel(
                    propName, csClosed, isStr ? StjTypeKind.EnumString : StjTypeKind.EnumNumeric,
                    string.Empty, string.Empty, string.Empty, string.Empty, null, null,
                    EquatableArray<StjCtorParamModel>.Empty, EquatableArray<StjObjectPropModel>.Empty, EquatableArray<PolymorphicVariantModel>.Empty);
                return propName;
            }

            var polyAttr = named.GetAttributes().FirstOrDefault(a =>
                string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonPolymorphicAttribute, StringComparison.Ordinal));
            var derivedAttrs = named.GetAttributes().Where(a =>
                string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonDerivedTypeAttribute, StringComparison.Ordinal)).ToList();

            _descriptors[propName] = polyAttr is not null || derivedAttrs.Count > 0
                ? StjObjectAnalyzer.BuildPolymorphicUnion(named, propName, csClosed, polyAttr, derivedAttrs, this)
                : StjObjectAnalyzer.BuildObject(named, propName, csClosed, null, null, this);
            return propName;
        }

        return string.Empty;
    }

    internal string CollectObjectWithDiscriminator(INamedTypeSymbol subType, string discProp, string discTag)
    {
        var csClosed = subType.ToDisplayString(GlobalFormat);
        var propName = NamingConventions.ToSafeTypePropertyName(csClosed);
        if (_descriptors.ContainsKey(propName) || !_visiting.Add(propName)) { return propName; }

        _descriptors[propName] = StjObjectAnalyzer.BuildObject(subType, propName, csClosed, discProp, discTag, this);
        return propName;
    }

    private string CollectCollection(string csClosed, ITypeSymbol elemType, string materializeKind)
    {
        var propName = NamingConventions.ToSafeTypePropertyName(csClosed);
        if (_descriptors.ContainsKey(propName) || !_visiting.Add(propName)) { return propName; }

        var elemProp = Collect(elemType);
        var elemCs = FormatClosedType(elemType);
        _descriptors[propName] = new StjTypeDescriptorModel(
            propName, csClosed, StjTypeKind.Collection, string.Empty, elemProp, elemCs,
            materializeKind, null, null, EquatableArray<StjCtorParamModel>.Empty,
            EquatableArray<StjObjectPropModel>.Empty, EquatableArray<PolymorphicVariantModel>.Empty);
        return propName;
    }

    private void RegisterScalar(string propName, string csClosed, string converterProp)
    {
        if (!_descriptors.ContainsKey(propName))
        {
            _descriptors[propName] = new StjTypeDescriptorModel(
                propName, csClosed, StjTypeKind.Scalar, converterProp, string.Empty, string.Empty,
                string.Empty, null, null, EquatableArray<StjCtorParamModel>.Empty,
                EquatableArray<StjObjectPropModel>.Empty, EquatableArray<PolymorphicVariantModel>.Empty);
        }
    }

    private static string FormatClosedType(ITypeSymbol type)
    {
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && type is INamedTypeSymbol nt)
        {
            return nt.TypeArguments[0].ToDisplayString(GlobalFormat) + "?";
        }

        return type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(GlobalFormat);
    }
}
