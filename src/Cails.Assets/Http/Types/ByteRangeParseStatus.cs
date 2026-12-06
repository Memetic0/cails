namespace Cails.Assets.Http.Types;

/// <summary>
/// Indicates the result of parsing an HTTP <c>Range</c> header.
/// </summary>
public enum ByteRangeParseStatus
{
    /// <summary>No valid <c>bytes=</c> range header was present.</summary>
    None = 0,

    /// <summary>A valid satisfiable byte slice was parsed.</summary>
    Valid = 1,

    /// <summary>The requested byte range cannot be satisfied for the resource length.</summary>
    Unsatisfiable = 2,
}
