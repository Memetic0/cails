using Cails.Generators.Models;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class ScalarTypeMapper
{
    public static bool IsUnsupportedType(ITypeSymbol type, string globalName, bool allowTypeParameters)
    {
        if (type is IPointerTypeSymbol or IFunctionPointerTypeSymbol) { return true; }
        if (type.TypeKind is TypeKind.Dynamic or TypeKind.Delegate or TypeKind.Error) { return true; }
        if (type.IsRefLikeType) { return true; }
        if (type is ITypeParameterSymbol && !allowTypeParameters) { return true; }
        if (type.SpecialType is SpecialType.System_Object or SpecialType.System_IntPtr or SpecialType.System_UIntPtr) { return true; }
        return globalName is "global::System.IO.Stream"
            or "global::System.Threading.Thread"
            or "global::System.Text.Json.JsonElement"
            or "global::System.Text.Json.JsonDocument"
            || globalName.StartsWith("global::System.Text.Json.Nodes.", StringComparison.Ordinal);
    }

    public static bool TryMapByteBuffer(ITypeSymbol core, string csType, bool isNullable, out TypeUsageModel? model)
    {
        var isByteArray = core is IArrayTypeSymbol arr && arr.ElementType.SpecialType == SpecialType.System_Byte;
        var isRomByte = core is INamedTypeSymbol nt
            && string.Equals(nt.OriginalDefinition.ToDisplayString(), "System.ReadOnlyMemory<T>", StringComparison.Ordinal)
            && nt.TypeArguments.Length == 1
            && nt.TypeArguments[0].SpecialType == SpecialType.System_Byte;

        if (!isByteArray && !isRomByte)
        {
            model = null;
            return false;
        }

        var ts = isNullable ? "Uint8Array | null" : "Uint8Array";
        model = new TypeUsageModel(
            csType,
            isRomByte ? "global::System.ReadOnlyMemory<byte>" : "global::System.Byte[]",
            isRomByte ? "Type_ReadOnlyMemory_Byte" : "Type_ByteArray",
            ts,
            isNullable,
            isByteBuffer: true,
            isReadOnlyMemoryByte: isRomByte,
            isInt64AsString: false,
            EquatableArray<string>.Empty,
            EquatableArray<string>.Empty);
        return true;
    }

    public static bool TryMapScalar(
        ITypeSymbol core,
        string csCore,
        string csType,
        bool isNullable,
        bool int64AsString,
        out TypeUsageModel? model)
    {
        var tsBase = core.SpecialType switch
        {
            SpecialType.System_Boolean => "boolean",
            SpecialType.System_String or SpecialType.System_Char => "string",
            SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16
                or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single
                or SpecialType.System_Double or SpecialType.System_Decimal => "number",
            SpecialType.System_Int64 or SpecialType.System_UInt64 => int64AsString ? "string" : "number",
            SpecialType.System_DateTime => "string",
            _ => csCore switch
            {
                "global::System.DateTimeOffset" or "global::System.DateOnly" or "global::System.TimeOnly"
                    or "global::System.TimeSpan" or "global::System.Guid" or "global::System.Uri"
                    or "global::System.Int128" or "global::System.UInt128" => "string",
                _ => null,
            },
        };

        if (tsBase is null)
        {
            model = null;
            return false;
        }

        var is64 = int64AsString && core.SpecialType is SpecialType.System_Int64 or SpecialType.System_UInt64;
        var ts = isNullable ? $"{tsBase} | null" : tsBase;
        model = new TypeUsageModel(
            csType,
            csCore,
            NamingConventions.ToSafeTypePropertyName(csCore),
            ts,
            isNullable,
            false,
            false,
            is64,
            EquatableArray<string>.Empty,
            EquatableArray<string>.Empty);
        return true;
    }

    public static string? GetStjConverterName(ITypeSymbol core, string csClosed) => core.SpecialType switch
    {
        SpecialType.System_Boolean => "BooleanConverter",
        SpecialType.System_String => "StringConverter",
        SpecialType.System_Char => "CharConverter",
        SpecialType.System_Byte => "ByteConverter",
        SpecialType.System_SByte => "SByteConverter",
        SpecialType.System_Int16 => "Int16Converter",
        SpecialType.System_UInt16 => "UInt16Converter",
        SpecialType.System_Int32 => "Int32Converter",
        SpecialType.System_UInt32 => "UInt32Converter",
        SpecialType.System_Int64 => "Int64Converter",
        SpecialType.System_UInt64 => "UInt64Converter",
        SpecialType.System_Single => "SingleConverter",
        SpecialType.System_Double => "DoubleConverter",
        SpecialType.System_Decimal => "DecimalConverter",
        SpecialType.System_DateTime => "DateTimeConverter",
        _ => csClosed switch
        {
            "global::System.DateTimeOffset" => "DateTimeOffsetConverter",
            "global::System.DateOnly" => "DateOnlyConverter",
            "global::System.TimeOnly" => "TimeOnlyConverter",
            "global::System.TimeSpan" => "TimeSpanConverter",
            "global::System.Guid" => "GuidConverter",
            "global::System.Uri" => "UriConverter",
            "global::System.Int128" => "Int128Converter",
            "global::System.UInt128" => "UInt128Converter",
            _ => null,
        },
    };
}
