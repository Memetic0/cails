using Cails.Generators.Models.Types;

namespace Cails.Generators.Models;

internal sealed class DtoTypeModel : IEquatable<DtoTypeModel>
{
    public DtoTypeModel(
        string key,
        string tsName,
        EquatableArray<string> typeParameters,
        DtoShapeKind shapeKind,
        bool isStringEnum,
        EquatableArray<DtoPropertyModel> properties,
        EquatableArray<EnumMemberModel> enumMembers,
        string? discriminatorProp,
        string? discriminatorTag,
        EquatableArray<PolymorphicVariantModel> variants,
        string? docSummary)
    {
        Key = key;
        TsName = tsName;
        TypeParameters = typeParameters;
        ShapeKind = shapeKind;
        IsStringEnum = isStringEnum;
        Properties = properties;
        EnumMembers = enumMembers;
        DiscriminatorProp = discriminatorProp;
        DiscriminatorTag = discriminatorTag;
        Variants = variants;
        DocSummary = docSummary;
    }

    public string Key { get; }
    public string TsName { get; }
    public EquatableArray<string> TypeParameters { get; }
    public DtoShapeKind ShapeKind { get; }
    public bool IsStringEnum { get; }
    public EquatableArray<DtoPropertyModel> Properties { get; }
    public EquatableArray<EnumMemberModel> EnumMembers { get; }
    public string? DiscriminatorProp { get; }
    public string? DiscriminatorTag { get; }
    public EquatableArray<PolymorphicVariantModel> Variants { get; }
    public string? DocSummary { get; }

    public bool Equals(DtoTypeModel? other)
        => other is not null
            && string.Equals(Key, other.Key, StringComparison.Ordinal)
            && string.Equals(TsName, other.TsName, StringComparison.Ordinal)
            && TypeParameters.Equals(other.TypeParameters)
            && ShapeKind == other.ShapeKind
            && IsStringEnum == other.IsStringEnum
            && Properties.Equals(other.Properties)
            && EnumMembers.Equals(other.EnumMembers)
            && string.Equals(DiscriminatorProp, other.DiscriminatorProp, StringComparison.Ordinal)
            && string.Equals(DiscriminatorTag, other.DiscriminatorTag, StringComparison.Ordinal)
            && Variants.Equals(other.Variants)
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is DtoTypeModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(
            HashCombiner.Combine(Key, TsName, TypeParameters, ShapeKind, IsStringEnum),
            HashCombiner.Combine(Properties, EnumMembers, DiscriminatorProp, DiscriminatorTag, Variants, DocSummary));
}
