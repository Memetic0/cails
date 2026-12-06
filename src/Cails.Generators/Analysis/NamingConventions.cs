using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cails.Generators.Analysis;

internal static class NamingConventions
{
    public static string ToCamelCase(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        if (name.Length == 1)
        {
            return char.ToLowerInvariant(name[0]).ToString();
        }

        var chars = name.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (i == 1 && !char.IsUpper(chars[i]))
            {
                break;
            }

            var hasNext = i + 1 < chars.Length;
            if (i > 0 && hasNext && !char.IsUpper(chars[i + 1]))
            {
                break;
            }

            chars[i] = char.ToLowerInvariant(chars[i]);
        }

        return new string(chars);
    }

    public static string ToPascalIdentifier(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        var upperNext = true;
        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(upperNext ? char.ToUpperInvariant(ch) : ch);
                upperNext = false;
            }
            else
            {
                upperNext = true;
            }
        }

        return sb.Length == 0 ? "Event" : sb.ToString();
    }

    public static string ToSafeTypePropertyName(string globalCSharpType)
    {
        var stripped = globalCSharpType.Replace("global::", string.Empty).Replace("[]", "_Array");
        var sb = new StringBuilder("Type_", stripped.Length + 8);
        foreach (var ch in stripped)
        {
            sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
        }

        return sb.ToString();
    }

    public static string EscapeStringLiteral(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n")
            .Replace("\t", "\\t");
    }

    public static string FormatCSharpDefaultLiteral(IParameterSymbol parameter)
    {
        if (!parameter.HasExplicitDefaultValue)
        {
            return "default";
        }

        var value = parameter.ExplicitDefaultValue;
        var type = parameter.Type;
        var nonNullType = type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && type is INamedTypeSymbol nt
            ? nt.TypeArguments[0]
            : type;

        if (value is null)
        {
            return type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
                ? $"default({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})"
                : "null";
        }

        if (nonNullType.TypeKind == TypeKind.Enum)
        {
            var enumType = nonNullType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var numeric = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
            return $"({enumType}){numeric}";
        }

        return value switch
        {
            bool b => b ? "true" : "false",
            string s => SymbolDisplay.FormatLiteral(s, quote: true),
            char c => SymbolDisplay.FormatLiteral(c, quote: true),
            float f => f.ToString("R", CultureInfo.InvariantCulture) + "f",
            double d => d.ToString("R", CultureInfo.InvariantCulture) + "d",
            decimal m => m.ToString(CultureInfo.InvariantCulture) + "m",
            long l => l.ToString(CultureInfo.InvariantCulture) + "L",
            ulong ul => ul.ToString(CultureInfo.InvariantCulture) + "UL",
            uint ui => ui.ToString(CultureInfo.InvariantCulture) + "U",
            byte by => "(byte)" + by.ToString(CultureInfo.InvariantCulture),
            sbyte sb => "(sbyte)" + sb.ToString(CultureInfo.InvariantCulture),
            short sh => "(short)" + sh.ToString(CultureInfo.InvariantCulture),
            ushort ush => "(ushort)" + ush.ToString(CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "default",
        };
    }
}
