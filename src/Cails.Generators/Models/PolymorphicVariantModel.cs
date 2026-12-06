namespace Cails.Generators.Models;

internal sealed class PolymorphicVariantModel : IEquatable<PolymorphicVariantModel>
{
    public PolymorphicVariantModel(string tagValue, string variantTsName, string variantCSharpType)
    {
        TagValue = tagValue;
        VariantTsName = variantTsName;
        VariantCSharpType = variantCSharpType;
    }

    public string TagValue { get; }
    public string VariantTsName { get; }
    public string VariantCSharpType { get; }

    public bool Equals(PolymorphicVariantModel? other)
        => other is not null
            && string.Equals(TagValue, other.TagValue, StringComparison.Ordinal)
            && string.Equals(VariantTsName, other.VariantTsName, StringComparison.Ordinal)
            && string.Equals(VariantCSharpType, other.VariantCSharpType, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is PolymorphicVariantModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(TagValue, VariantTsName, VariantCSharpType);
}
