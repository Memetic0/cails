using System.Text;
using Cails.Generators.Models;
using Cails.Generators.Models.Types;

namespace Cails.Generators.Emission;

internal static class CSharpProtoScalarEmitter
{
    public static void AppendScalarCodec(StringBuilder sb, StjTypeDescriptorModel d)
    {
        var cs = d.CSharpClosedType;
        var p = d.PropName;
        var nullableSuffix = IsRefScalar(d.ScalarConverterProp) ? "?" : string.Empty;

        sb.Append("    internal static void WriteField_").Append(p)
          .Append("(global::Cails.Core.Bridge.Protobuf.ProtoWriter w, int tag, ").Append(cs).Append(nullableSuffix).Append(" v)\n    {\n");
        sb.Append("        ").Append(BuildScalarWriteStmt(d.ScalarConverterProp)).Append('\n');
        sb.Append("    }\n\n");

        sb.Append("    internal static ").Append(cs).Append(" ReadField_").Append(p)
          .Append("(ref global::Cails.Core.Bridge.Protobuf.ProtoReader r)\n    {\n");
        sb.Append("        ").Append(BuildScalarReadStmt(d.ScalarConverterProp, cs)).Append('\n');
        sb.Append("    }\n\n");
    }

    public static void AppendEnumCodec(StringBuilder sb, StjTypeDescriptorModel d)
    {
        var cs = d.CSharpClosedType;
        var p = d.PropName;
        var isStr = d.Kind == StjTypeKind.EnumString;

        sb.Append("    internal static void WriteField_").Append(p)
          .Append("(global::Cails.Core.Bridge.Protobuf.ProtoWriter w, int tag, ").Append(cs).Append(" v)\n    {\n");
        sb.Append(isStr
            ? "        w.WriteStringField(tag, v.ToString());\n"
            : "        w.WriteInt32Field(tag, (int)v);\n");
        sb.Append("    }\n\n");

        sb.Append("    internal static ").Append(cs).Append(" ReadField_").Append(p)
          .Append("(ref global::Cails.Core.Bridge.Protobuf.ProtoReader r)\n    {\n");
        sb.Append(isStr
            ? $"        return global::System.Enum.Parse<{cs}>(r.ReadString(), true);\n"
            : $"        return ({cs})r.ReadInt32();\n");
        sb.Append("    }\n\n");
    }

    public static bool IsRefScalar(string conv)
        => conv is "StringConverter" or "ByteArrayConverter" or "UriConverter";

    public static string BuildScalarWriteStmt(string conv) => conv switch
    {
        "BooleanConverter" => "w.WriteBoolField(tag, v);",
        "StringConverter" => "if (v is not null) { w.WriteStringField(tag, v); }",
        "CharConverter" => "w.WriteStringField(tag, v.ToString());",
        "ByteConverter" or "UInt16Converter" or "UInt32Converter" => "w.WriteUInt32Field(tag, v);",
        "SByteConverter" or "Int16Converter" or "Int32Converter" => "w.WriteInt32Field(tag, v);",
        "Int64Converter" => "w.WriteInt64Field(tag, v);",
        "UInt64Converter" => "w.WriteUInt64Field(tag, v);",
        "SingleConverter" => "w.WriteFloatField(tag, v);",
        "DoubleConverter" => "w.WriteDoubleField(tag, v);",
        "DecimalConverter" => "w.WriteStringField(tag, v.ToString(global::System.Globalization.CultureInfo.InvariantCulture));",
        "ByteArrayConverter" => "if (v is not null) { w.WriteBytesField(tag, v); }",
        "ReadOnlyMemoryByteConverter" => "w.WriteBytesField(tag, v.Span);",
        "DateTimeOffsetConverter" => "w.WriteStringField(tag, v.ToString(\"O\", global::System.Globalization.CultureInfo.InvariantCulture));",
        "DateTimeConverter" => "w.WriteStringField(tag, v.ToString(\"O\", global::System.Globalization.CultureInfo.InvariantCulture));",
        "DateOnlyConverter" => "w.WriteStringField(tag, v.ToString(\"yyyy-MM-dd\", global::System.Globalization.CultureInfo.InvariantCulture));",
        "TimeOnlyConverter" => "w.WriteStringField(tag, v.ToString(\"O\", global::System.Globalization.CultureInfo.InvariantCulture));",
        "TimeSpanConverter" => "w.WriteStringField(tag, v.ToString(\"c\", global::System.Globalization.CultureInfo.InvariantCulture));",
        "GuidConverter" => "w.WriteStringField(tag, v.ToString(\"D\"));",
        "UriConverter" => "if (v is not null) { w.WriteStringField(tag, v.ToString()); }",
        "Int128Converter" or "UInt128Converter" => "w.WriteStringField(tag, v.ToString(global::System.Globalization.CultureInfo.InvariantCulture));",
        _ => "if (v is not null) { w.WriteStringField(tag, v.ToString() ?? string.Empty); }",
    };

    public static string BuildScalarReadStmt(string conv, string cs) => conv switch
    {
        "BooleanConverter" => "return r.ReadBool();",
        "StringConverter" => "return r.ReadString();",
        "CharConverter" => "var s = r.ReadString(); return s.Length > 0 ? s[0] : '\\0';",
        "ByteConverter" or "UInt16Converter" or "UInt32Converter" => $"return ({cs})r.ReadVarint32();",
        "SByteConverter" or "Int16Converter" or "Int32Converter" => $"return ({cs})r.ReadInt32();",
        "Int64Converter" => "return r.ReadInt64();",
        "UInt64Converter" => "return r.ReadVarint64();",
        "SingleConverter" => "return r.ReadFloat();",
        "DoubleConverter" => "return r.ReadDouble();",
        "DecimalConverter" => "return decimal.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture);",
        "ByteArrayConverter" => "return r.ReadBytes();",
        "ReadOnlyMemoryByteConverter" => "return new global::System.ReadOnlyMemory<byte>(r.ReadBytes());",
        "DateTimeOffsetConverter" => "return global::System.DateTimeOffset.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture);",
        "DateTimeConverter" => "return global::System.DateTime.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture, global::System.Globalization.DateTimeStyles.RoundtripKind);",
        "DateOnlyConverter" => "return global::System.DateOnly.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture);",
        "TimeOnlyConverter" => "return global::System.TimeOnly.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture);",
        "TimeSpanConverter" => "return global::System.TimeSpan.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture);",
        "GuidConverter" => "return global::System.Guid.Parse(r.ReadString());",
        "UriConverter" => "return new global::System.Uri(r.ReadString(), global::System.UriKind.RelativeOrAbsolute);",
        "Int128Converter" => "return global::System.Int128.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture);",
        "UInt128Converter" => "return global::System.UInt128.Parse(r.ReadString(), global::System.Globalization.CultureInfo.InvariantCulture);",
        _ => $"throw new global::System.NotSupportedException(\"Unsupported scalar Protobuf reader for '{cs}'.\");",
    };
}
