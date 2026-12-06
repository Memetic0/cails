using Cails.Generators.Models.Types;

namespace Cails.Generators.Models;

internal sealed class StjTypeDescriptorModel : IEquatable<StjTypeDescriptorModel>
{
    public StjTypeDescriptorModel(
        string propName,
        string cSharpClosedType,
        StjTypeKind kind,
        string scalarConverterProp,
        string innerTypePropName,
        string innerCSharpType,
        string materializeKind,
        string? discriminatorProp,
        string? discriminatorTag,
        EquatableArray<StjCtorParamModel> ctorParams,
        EquatableArray<StjObjectPropModel> props,
        EquatableArray<PolymorphicVariantModel> variants)
    {
        PropName = propName;
        CSharpClosedType = cSharpClosedType;
        Kind = kind;
        ScalarConverterProp = scalarConverterProp;
        InnerTypePropName = innerTypePropName;
        InnerCSharpType = innerCSharpType;
        MaterializeKind = materializeKind;
        DiscriminatorProp = discriminatorProp;
        DiscriminatorTag = discriminatorTag;
        CtorParams = ctorParams;
        Props = props;
        Variants = variants;
    }

    public string PropName { get; }
    public string CSharpClosedType { get; }
    public StjTypeKind Kind { get; }
    public string ScalarConverterProp { get; }
    public string InnerTypePropName { get; }
    public string InnerCSharpType { get; }
    public string MaterializeKind { get; }
    public string? DiscriminatorProp { get; }
    public string? DiscriminatorTag { get; }
    public EquatableArray<StjCtorParamModel> CtorParams { get; }
    public EquatableArray<StjObjectPropModel> Props { get; }
    public EquatableArray<PolymorphicVariantModel> Variants { get; }

    public bool Equals(StjTypeDescriptorModel? other)
        => other is not null
            && string.Equals(PropName, other.PropName, StringComparison.Ordinal)
            && string.Equals(CSharpClosedType, other.CSharpClosedType, StringComparison.Ordinal)
            && Kind == other.Kind
            && string.Equals(ScalarConverterProp, other.ScalarConverterProp, StringComparison.Ordinal)
            && string.Equals(InnerTypePropName, other.InnerTypePropName, StringComparison.Ordinal)
            && string.Equals(InnerCSharpType, other.InnerCSharpType, StringComparison.Ordinal)
            && string.Equals(MaterializeKind, other.MaterializeKind, StringComparison.Ordinal)
            && string.Equals(DiscriminatorProp, other.DiscriminatorProp, StringComparison.Ordinal)
            && string.Equals(DiscriminatorTag, other.DiscriminatorTag, StringComparison.Ordinal)
            && CtorParams.Equals(other.CtorParams)
            && Props.Equals(other.Props)
            && Variants.Equals(other.Variants);

    public override bool Equals(object? obj) => obj is StjTypeDescriptorModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(
            HashCombiner.Combine(PropName, CSharpClosedType, Kind, ScalarConverterProp, InnerTypePropName, InnerCSharpType),
            HashCombiner.Combine(MaterializeKind, DiscriminatorProp, DiscriminatorTag, CtorParams, Props, Variants));
}
