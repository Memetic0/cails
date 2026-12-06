namespace Cails.Assets.Http.Types;

/// <summary>
/// Represents a parsed inclusive HTTP byte range slice (<c>Start..End</c>) within a resource of <see cref="TotalLength"/> bytes.
/// </summary>
/// <param name="Status">Parse and satisfiability status.</param>
/// <param name="Start">Inclusive start offset in bytes.</param>
/// <param name="End">Inclusive end offset in bytes.</param>
/// <param name="TotalLength">Total length of the underlying resource.</param>
public readonly record struct ByteRangeSlice(
    ByteRangeParseStatus Status,
    int Start,
    int End,
    int TotalLength)
{
    /// <summary>Gets the number of bytes in this inclusive range slice.</summary>
    public int Length => Status == ByteRangeParseStatus.Valid ? End - Start + 1 : 0;
}
