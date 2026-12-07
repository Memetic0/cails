using System.Globalization;
using Cails.Generators.Diagnostics.Types;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class FieldTagAllocator
{
    private const int MaxProtobufFieldNumber = 536_870_911;
    private const int ReservedStart = 19_000;
    private const int ReservedEnd = 19_999;
    private const int NullSentinelStart = 1_001;
    private const int NullSentinelEnd = 1_999;

    public static bool TryGetRawFieldTag(ISymbol symbol, out int tag)
    {
        var attrs = symbol.GetAttributes();
        if (!attrs.IsEmpty)
        {
            foreach (var attr in attrs)
            {
                if (attr.AttributeClass?.Name == "CailsFieldAttribute"
                    && string.Equals(attr.AttributeClass.ToDisplayString(), WellKnownMetadataNames.CailsFieldAttribute, StringComparison.Ordinal)
                    && attr.ConstructorArguments.Length > 0
                    && attr.ConstructorArguments[0].Value is int value)
                {
                    tag = value;
                    return true;
                }
            }
        }

        tag = 0;
        return false;
    }

    public static int[] Allocate(
        IReadOnlyList<ISymbol> symbols,
        string ownerName,
        Compilation? compilation,
        List<DiagnosticReportInfo>? diagnostics,
        bool reserveNullSentinelRange,
        CancellationToken ct)
    {
        var tags = new int[symbols.Count];
        var used = new HashSet<int>();

        // Pass 1: validate and reserve all explicit [CailsField(Order)] tags.
        for (var i = 0; i < symbols.Count; i++)
        {
            var sym = symbols[i];
            if (!TryGetRawFieldTag(sym, out var explicitTag)) { continue; }

            var error = ValidateTag(explicitTag, used, reserveNullSentinelRange);
            if (error is not null)
            {
                if (diagnostics is not null)
                {
                    DiagnosticReportInfo.TryAdd(
                        diagnostics, compilation, "CAILS005", sym.Locations.FirstOrDefault(),
                        [explicitTag.ToString(CultureInfo.InvariantCulture), ownerName, sym.Name, error], ct);
                }

                continue;
            }

            used.Add(explicitTag);
            tags[i] = explicitTag;
        }

        // Pass 2: assign sequential unreserved field numbers to remaining members.
        var next = 1;
        for (var i = 0; i < symbols.Count; i++)
        {
            if (tags[i] != 0) { continue; }
            while (used.Contains(next) || IsReserved(next, reserveNullSentinelRange))
            {
                next++;
            }

            used.Add(next);
            tags[i] = next++;
        }

        return tags;
    }

    private static string? ValidateTag(int tag, HashSet<int> used, bool reserveNullSentinelRange)
    {
        if (tag <= 0 || tag > MaxProtobufFieldNumber) { return "field number must be between 1 and 536870911"; }
        if (tag is >= ReservedStart and <= ReservedEnd) { return "field numbers 19000-19999 are reserved by Protobuf"; }
        if (reserveNullSentinelRange && tag is >= NullSentinelStart and <= NullSentinelEnd) { return "field numbers 1001-1999 are reserved for nullable-default parameter sentinels"; }
        if (used.Contains(tag)) { return "duplicate field number already used by another member"; }
        return null;
    }

    private static bool IsReserved(int tag, bool reserveNullSentinelRange)
        => tag is >= ReservedStart and <= ReservedEnd
            || (reserveNullSentinelRange && tag is >= NullSentinelStart and <= NullSentinelEnd);
}
