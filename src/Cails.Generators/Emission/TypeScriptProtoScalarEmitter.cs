using System.Text;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;

namespace Cails.Generators.Emission;

internal static class TypeScriptProtoScalarEmitter
{
    public static void EmitScalar(StringBuilder sb, StjTypeDescriptorModel d)
    {
        var wStmt = d.ScalarConverterProp switch
        {
            "BooleanConverter" => "w.writeBoolField(tag, Boolean(v));",
            "ByteConverter" or "UInt16Converter" or "UInt32Converter" => "w.writeUInt32Field(tag, Number(v));",
            "SByteConverter" or "Int16Converter" or "Int32Converter" => "w.writeInt32Field(tag, Number(v));",
            "Int64Converter" => "w.writeInt64Field(tag, typeof v === \"string\" ? v : Number(v));",
            "UInt64Converter" => "w.writeUInt64Field(tag, typeof v === \"string\" ? v : Number(v));",
            "SingleConverter" => "w.writeFloatField(tag, Number(v));",
            "DoubleConverter" => "w.writeDoubleField(tag, Number(v));",
            "DecimalConverter" => "w.writeStringField(tag, String(v));",
            "ByteArrayConverter" or "ReadOnlyMemoryByteConverter" => "if (v instanceof Uint8Array) { w.writeBytesField(tag, v); }",
            _ => "if (v !== null && v !== undefined) { w.writeStringField(tag, String(v)); }",
        };
        var rExpr = d.ScalarConverterProp switch
        {
            "BooleanConverter" => "r.readBool()",
            "ByteConverter" or "UInt16Converter" or "UInt32Converter" => "r.readVarint32()",
            "SByteConverter" or "Int16Converter" or "Int32Converter" => "r.readInt32()",
            "Int64Converter" => "r.readInt64Number()",
            "UInt64Converter" => "r.readUInt64Number()",
            "SingleConverter" => "r.readFloat()",
            "DoubleConverter" => "r.readDouble()",
            "DecimalConverter" => "Number(r.readString())",
            "ByteArrayConverter" or "ReadOnlyMemoryByteConverter" => "r.readBytes()",
            _ => "r.readString()",
        };
        sb.Append($"export function writeField_{d.PropName}(w: ProtoWriter, tag: number, v: unknown): void {{ {wStmt} }}\n");
        sb.Append($"export function readField_{d.PropName}(r: ProtoReader): unknown {{ return {rExpr}; }}\n\n");
    }

    public static string DefaultTsInitializer(StjObjectPropModel prop, SortedDictionary<string, StjTypeDescriptorModel> descs)
    {
        if (prop.CSharpType.EndsWith("?", StringComparison.Ordinal)) { return "null"; }
        if (descs.TryGetValue(prop.TypePropName, out var desc))
        {
            if (desc.Kind == StjTypeKind.Collection) { return "[]"; }
            if (desc.Kind == StjTypeKind.StringDictionary) { return "{}"; }
            if (desc.Kind == StjTypeKind.Scalar)
            {
                return desc.ScalarConverterProp switch
                {
                    "BooleanConverter" => "false",
                    "ByteArrayConverter" or "ReadOnlyMemoryByteConverter" => "new Uint8Array(0)",
                    "ByteConverter" or "SByteConverter" or "Int16Converter" or "UInt16Converter"
                        or "Int32Converter" or "UInt32Converter" or "SingleConverter"
                        or "DoubleConverter" or "DecimalConverter" => "0",
                    "Int64Converter" or "UInt64Converter" => prop.IsInt64AsString ? "\"0\"" : "0",
                    _ => "\"\"",
                };
            }
        }

        return "null";
    }
}
