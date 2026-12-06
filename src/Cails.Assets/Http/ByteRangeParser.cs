using System.Globalization;
using Cails.Assets.Http.Types;

namespace Cails.Assets.Http;

/// <summary>
/// Parses single-range RFC 9110 HTTP <c>Range: bytes=...</c> headers for media scrubbing and partial responses.
/// </summary>
public static class ByteRangeParser
{
    private const string Prefix = "bytes=";

    /// <summary>
    /// Parses a <c>Range</c> header value against a resource of <paramref name="totalLength"/> bytes.
    /// </summary>
    /// <param name="rangeHeader">Raw <c>Range</c> header string.</param>
    /// <param name="totalLength">Total resource size in bytes.</param>
    public static ByteRangeSlice Parse(string? rangeHeader, int totalLength)
    {
        if (string.IsNullOrWhiteSpace(rangeHeader)
            || !rangeHeader.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return new ByteRangeSlice(ByteRangeParseStatus.None, 0, 0, totalLength);
        }

        if (totalLength <= 0)
        {
            return new ByteRangeSlice(ByteRangeParseStatus.Unsatisfiable, 0, 0, totalLength);
        }

        var spec = rangeHeader[Prefix.Length..].Trim();
        var commaIndex = spec.IndexOf(',');
        if (commaIndex >= 0)
        {
            spec = spec[..commaIndex].Trim();
        }

        var dashIndex = spec.IndexOf('-');
        if (dashIndex < 0)
        {
            return new ByteRangeSlice(ByteRangeParseStatus.Unsatisfiable, 0, 0, totalLength);
        }

        var startPart = spec[..dashIndex].Trim();
        var endPart = spec[(dashIndex + 1)..].Trim();

        if (string.IsNullOrEmpty(startPart))
        {
            // Suffix range: bytes=-N
            if (!int.TryParse(endPart, NumberStyles.None, CultureInfo.InvariantCulture, out var suffix) || suffix <= 0)
            {
                return new ByteRangeSlice(ByteRangeParseStatus.Unsatisfiable, 0, 0, totalLength);
            }

            var start = Math.Max(0, totalLength - suffix);
            return new ByteRangeSlice(ByteRangeParseStatus.Valid, start, totalLength - 1, totalLength);
        }

        if (!int.TryParse(startPart, NumberStyles.None, CultureInfo.InvariantCulture, out var rangeStart)
            || rangeStart >= totalLength)
        {
            return new ByteRangeSlice(ByteRangeParseStatus.Unsatisfiable, 0, 0, totalLength);
        }

        int rangeEnd;
        if (string.IsNullOrEmpty(endPart))
        {
            rangeEnd = totalLength - 1;
        }
        else if (!int.TryParse(endPart, NumberStyles.None, CultureInfo.InvariantCulture, out rangeEnd)
                 || rangeEnd < rangeStart)
        {
            return new ByteRangeSlice(ByteRangeParseStatus.Unsatisfiable, 0, 0, totalLength);
        }
        else
        {
            rangeEnd = Math.Min(rangeEnd, totalLength - 1);
        }

        return new ByteRangeSlice(ByteRangeParseStatus.Valid, rangeStart, rangeEnd, totalLength);
    }
}
