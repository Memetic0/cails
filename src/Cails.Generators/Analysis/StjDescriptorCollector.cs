using Cails.Generators.Diagnostics.Types;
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
    private readonly Compilation? _compilation;
    private readonly List<DiagnosticReportInfo>? _diagnostics;
    private readonly CancellationToken _ct;

    public StjDescriptorCollector(Compilation? compilation = null, List<DiagnosticReportInfo>? diagnostics = null, CancellationToken ct = default)
    {
        _compilation = compilation; _diagnostics = diagnostics; _ct = ct;
    }

    internal Compilation? Compilation => _compilation;
    internal List<DiagnosticReportInfo>? Diagnostics => _diagnostics;
    internal CancellationToken CancellationToken => _ct;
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
        if (core is IArrayTypeSymbol byteArr && byteArr.ElementType.SpecialType == SpecialType.System_Byte) { RegisterScalar("Type_ByteArray", "global::System.Byte[]", "ByteArrayConverter"); return "Type_ByteArray"; }
        if (core is INamedTypeSymbol romNt && string.Equals(romNt.OriginalDefinition.ToDisplayString(), "System.ReadOnlyMemory<T>", StringComparison.Ordinal) && romNt.TypeArguments.Length == 1 && romNt.TypeArguments[0].SpecialType == SpecialType.System_Byte)
        {
            RegisterScalar("Type_ReadOnlyMemory_Byte", "global::System.ReadOnlyMemory<byte>", "ReadOnlyMemoryByteConverter");
            return "Type_ReadOnlyMemory_Byte";
        }
        var csClosed = core.ToDisplayString(GlobalFormat);
        if (ScalarTypeMapper.IsUnsupportedType(core, csClosed, false)) { return string.Empty; }
        var scalarConv = ScalarTypeMapper.GetStjConverterName(core, csClosed);
        if (scalarConv is not null) { var sp = NamingConventions.ToSafeTypePropertyName(csClosed); RegisterScalar(sp, csClosed, scalarConv); return sp; }

        if (core is IArrayTypeSymbol arr) { return CollectCollection(csClosed, arr.ElementType, "Array"); }
        if (core is INamedTypeSymbol nt && nt.IsGenericType && TryCollectGenericCollection(nt, csClosed, out var collProp)) { return collProp; }
        if (core is INamedTypeSymbol named) { return CollectNamed(named, csClosed); }
        return string.Empty;
    }

    internal string CollectObjectWithDiscriminator(INamedTypeSymbol subType, string discProp, string discTag)
    {
        var csClosed = subType.ToDisplayString(GlobalFormat);
        var propName = NamingConventions.ToSafeTypePropertyName(csClosed);
        if (_descriptors.TryGetValue(propName, out var existing))
        {
            if (existing.DiscriminatorProp is null)
            {
                _descriptors[propName] = StjObjectAnalyzer.BuildObject(subType, propName, csClosed, discProp, discTag, this);
            }

            return propName;
        }

        if (!_visiting.Add(propName)) { return propName; }
        _descriptors[propName] = StjObjectAnalyzer.BuildObject(subType, propName, csClosed, discProp, discTag, this);
        return propName;
    }

    private bool TryCollectGenericCollection(INamedTypeSymbol nt, string csClosed, out string propName)
    {
        var orig = nt.OriginalDefinition.ToDisplayString();
        if (orig is "System.Collections.Generic.Dictionary<TKey, TValue>" or "System.Collections.Generic.IDictionary<TKey, TValue>" or "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>")
        {
            var valProp = Collect(nt.TypeArguments[1]);
            var valCs = FormatClosedType(nt.TypeArguments[1]);
            propName = NamingConventions.ToSafeTypePropertyName(csClosed);
            if (!_descriptors.ContainsKey(propName))
            {
                _descriptors[propName] = new StjTypeDescriptorModel(
                    propName, csClosed, StjTypeKind.StringDictionary, string.Empty, valProp, valCs,
                    "Dictionary", null, null, EquatableArray<StjCtorParamModel>.Empty,
                    EquatableArray<StjObjectPropModel>.Empty, EquatableArray<PolymorphicVariantModel>.Empty);
            }

            return true;
        }

        if (orig is "System.Collections.Generic.List<T>" or "System.Collections.Generic.IList<T>" or "System.Collections.Generic.ICollection<T>") { propName = CollectCollection(csClosed, nt.TypeArguments[0], "List"); return true; }
        if (orig is "System.Collections.Generic.IReadOnlyList<T>" or "System.Collections.Generic.IReadOnlyCollection<T>" or "System.Collections.Generic.IEnumerable<T>") { propName = CollectCollection(csClosed, nt.TypeArguments[0], "Array"); return true; }
        if (orig == "System.Collections.Immutable.ImmutableArray<T>") { propName = CollectCollection(csClosed, nt.TypeArguments[0], "ImmutableArray"); return true; }
        propName = string.Empty;
        return false;
    }

    private string CollectNamed(INamedTypeSymbol named, string csClosed)
    {
        var propName = NamingConventions.ToSafeTypePropertyName(csClosed);
        if (_descriptors.ContainsKey(propName) || !_visiting.Add(propName)) { return propName; }

        if (named.TypeKind == TypeKind.Enum)
        {
            var isStr = named.GetAttributes().Any(a =>
                string.Equals(a.AttributeClass?.ToDisplayString(), WellKnownMetadataNames.JsonConverterAttribute, StringComparison.Ordinal)
                && a.ConstructorArguments.Length > 0 && a.ConstructorArguments[0].Value is INamedTypeSymbol conv
                && conv.Name.IndexOf("JsonStringEnumConverter", StringComparison.Ordinal) >= 0);
            _descriptors[propName] = new StjTypeDescriptorModel(
                propName, csClosed, isStr ? StjTypeKind.EnumString : StjTypeKind.EnumNumeric,
                string.Empty, string.Empty, string.Empty, string.Empty, null, null,
                EquatableArray<StjCtorParamModel>.Empty, EquatableArray<StjObjectPropModel>.Empty, EquatableArray<PolymorphicVariantModel>.Empty);
            return propName;
        }

        var (polyAttr, derivedAttrs) = PolymorphicAttributeInspector.GetDirectPolymorphicAttributes(named);
        if (polyAttr is not null || derivedAttrs.Count > 0)
        {
            _descriptors[propName] = StjObjectAnalyzer.BuildPolymorphicUnion(named, propName, csClosed, polyAttr, derivedAttrs, this);
            return propName;
        }

        var (discProp, discTag) = PolymorphicAttributeInspector.FindInheritedDiscriminator(named);
        _descriptors[propName] = StjObjectAnalyzer.BuildObject(named, propName, csClosed, discProp, discTag, this);
        return propName;
    }

    private string CollectCollection(string csClosed, ITypeSymbol elemType, string materializeKind)
    {
        var propName = NamingConventions.ToSafeTypePropertyName(csClosed);
        if (_descriptors.ContainsKey(propName) || !_visiting.Add(propName)) { return propName; }
        var elemProp = Collect(elemType);
        _descriptors[propName] = new StjTypeDescriptorModel(
            propName, csClosed, StjTypeKind.Collection, string.Empty, elemProp, FormatClosedType(elemType),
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
        => type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && type is INamedTypeSymbol nt
            ? nt.TypeArguments[0].ToDisplayString(GlobalFormat) + "?"
            : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(GlobalFormat);
}
