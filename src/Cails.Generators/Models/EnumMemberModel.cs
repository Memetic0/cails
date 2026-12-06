namespace Cails.Generators.Models;

internal sealed class EnumMemberModel : IEquatable<EnumMemberModel>
{
    public EnumMemberModel(string name, string numericValue, string stringValue, string? docSummary)
    {
        Name = name;
        NumericValue = numericValue;
        StringValue = stringValue;
        DocSummary = docSummary;
    }

    public string Name { get; }
    public string NumericValue { get; }
    public string StringValue { get; }
    public string? DocSummary { get; }

    public bool Equals(EnumMemberModel? other)
        => other is not null
            && string.Equals(Name, other.Name, StringComparison.Ordinal)
            && string.Equals(NumericValue, other.NumericValue, StringComparison.Ordinal)
            && string.Equals(StringValue, other.StringValue, StringComparison.Ordinal)
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is EnumMemberModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(Name, NumericValue, StringValue, DocSummary);
}
