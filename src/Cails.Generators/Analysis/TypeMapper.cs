using Cails.Generators.Models;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class TypeMapper
{
    private static readonly SymbolDisplayFormat GlobalFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.None);

    public static TypeUsageModel? MapType(
        ITypeSymbol type,
        bool int64AsString,
        bool allowTypeParameters,
        DtoGraphCollector collector)
    {
        var isNullable = false;
        var core = type;

        if (core.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && core is INamedTypeSymbol nullableStruct)
        {
            isNullable = true;
            core = nullableStruct.TypeArguments[0];
        }
        else if (core.NullableAnnotation == NullableAnnotation.Annotated)
        {
            isNullable = true;
            core = core.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        }

        var csCore = core is ITypeParameterSymbol ? core.Name : core.ToDisplayString(GlobalFormat);
        if (ScalarTypeMapper.IsUnsupportedType(core, csCore, allowTypeParameters))
        {
            return null;
        }

        if (core is ITypeParameterSymbol tp)
        {
            var tpTs = isNullable ? $"{tp.Name} | null" : tp.Name;
            return new TypeUsageModel(tp.Name, string.Empty, string.Empty, tpTs, isNullable, false, false, false, EquatableArray<string>.Empty, EquatableArray<string>.Empty);
        }

        var csType = isNullable ? csCore + "?" : csCore;
        if (ScalarTypeMapper.TryMapByteBuffer(core, csType, isNullable, out var byteModel)) { return byteModel; }
        if (ScalarTypeMapper.TryMapScalar(core, csCore, csType, isNullable, int64AsString, out var scalarModel)) { return scalarModel; }

        var refs = new SortedSet<string>(StringComparer.Ordinal);
        var extras = new SortedSet<string>(StringComparer.Ordinal);
        if (TryMapCollectionOrDictionary(core, csCore, csType, isNullable, allowTypeParameters, collector, refs, extras, out var collModel))
        {
            return collModel;
        }

        return core is INamedTypeSymbol named
            ? MapNamedDtoOrEnum(named, csCore, csType, isNullable, allowTypeParameters, collector, refs, extras)
            : null;
    }

    private static bool TryMapCollectionOrDictionary(
        ITypeSymbol core,
        string csCore,
        string csType,
        bool isNullable,
        bool allowTypeParameters,
        DtoGraphCollector collector,
        SortedSet<string> refs,
        SortedSet<string> extras,
        out TypeUsageModel? model)
    {
        if (core is IArrayTypeSymbol arr)
        {
            var elem = MapType(arr.ElementType, false, allowTypeParameters, collector);
            if (elem is null) { model = null; return true; }
            MergeRefsAndExtras(elem, refs, extras);
            var elemTs = elem.TsType.IndexOf('|') >= 0 ? $"({elem.TsType})[]" : $"{elem.TsType}[]";
            model = BuildAggregate(csType, csCore, isNullable ? $"{elemTs} | null" : elemTs, isNullable, refs, extras);
            return true;
        }

        if (core is not INamedTypeSymbol nt || !nt.IsGenericType)
        {
            model = null;
            return false;
        }

        var orig = nt.OriginalDefinition.ToDisplayString();
        if (orig is "System.Collections.Generic.Dictionary<TKey, TValue>"
            or "System.Collections.Generic.IDictionary<TKey, TValue>"
            or "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>")
        {
            if (nt.TypeArguments[0].SpecialType != SpecialType.System_String) { model = null; return true; }
            var val = MapType(nt.TypeArguments[1], false, allowTypeParameters, collector);
            if (val is null) { model = null; return true; }
            MergeRefsAndExtras(val, refs, extras);
            var ts = $"Record<string, {val.TsType}>";
            model = BuildAggregate(csType, csCore, isNullable ? $"{ts} | null" : ts, isNullable, refs, extras);
            return true;
        }

        if (orig is "System.Collections.Generic.List<T>" or "System.Collections.Generic.IList<T>"
            or "System.Collections.Generic.IReadOnlyList<T>" or "System.Collections.Generic.IEnumerable<T>"
            or "System.Collections.Generic.ICollection<T>" or "System.Collections.Generic.IReadOnlyCollection<T>"
            or "System.Collections.Immutable.ImmutableArray<T>")
        {
            var elem = MapType(nt.TypeArguments[0], false, allowTypeParameters, collector);
            if (elem is null) { model = null; return true; }
            MergeRefsAndExtras(elem, refs, extras);
            var elemTs = elem.TsType.IndexOf('|') >= 0 ? $"({elem.TsType})[]" : $"{elem.TsType}[]";
            model = BuildAggregate(csType, csCore, isNullable ? $"{elemTs} | null" : elemTs, isNullable, refs, extras);
            return true;
        }

        model = null;
        return false;
    }

    private static TypeUsageModel? MapNamedDtoOrEnum(
        INamedTypeSymbol named,
        string csCore,
        string csType,
        bool isNullable,
        bool allowTypeParameters,
        DtoGraphCollector collector,
        SortedSet<string> refs,
        SortedSet<string> extras)
    {
        var dtoName = collector.Collect(named);
        if (dtoName is null) { return null; }

        refs.Add(dtoName);
        var tsBase = dtoName;
        if (named.IsGenericType)
        {
            var argTs = new List<string>(named.TypeArguments.Length);
            foreach (var arg in named.TypeArguments)
            {
                var mapped = MapType(arg, false, allowTypeParameters, collector);
                if (mapped is null) { return null; }
                MergeRefsAndExtras(mapped, refs, extras);
                argTs.Add(mapped.TsType);
            }

            tsBase = $"{dtoName}<{string.Join(", ", argTs)}>";
        }

        var isPoly = named.GetAttributes().Any(a =>
            a.AttributeClass?.Name is "JsonPolymorphicAttribute" or "JsonDerivedTypeAttribute");

        return BuildAggregate(csType, csCore, isNullable ? $"{tsBase} | null" : tsBase, isNullable, refs, extras, isPoly);
    }

    private static void MergeRefsAndExtras(TypeUsageModel child, SortedSet<string> refs, SortedSet<string> extras)
    {
        foreach (var r in child.ReferencedTsNames) { refs.Add(r); }
        if (!string.IsNullOrEmpty(child.StjTargetType)) { extras.Add(child.StjTargetType); }
        foreach (var e in child.ExtraStjTypes) { extras.Add(e); }
    }

    private static TypeUsageModel BuildAggregate(
        string csType, string csCore, string ts, bool isNullable, SortedSet<string> refs, SortedSet<string> extras, bool isPolymorphic = false)
        => new(
            csType, csCore, NamingConventions.ToSafeTypePropertyName(csCore), ts, isNullable,
            false, false, false,
            new EquatableArray<string>(refs.ToArray()),
            new EquatableArray<string>(extras.ToArray()),
            isPolymorphic);
}
