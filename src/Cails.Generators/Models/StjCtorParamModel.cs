namespace Cails.Generators.Models;

internal sealed class StjCtorParamModel : IEquatable<StjCtorParamModel>
{
    public StjCtorParamModel(string jsonName, string cSharpType, string typePropName, string defaultExpr, bool isPolymorphic = false)
    {
        JsonName = jsonName;
        CSharpType = cSharpType;
        TypePropName = typePropName;
        DefaultExpr = defaultExpr;
        IsPolymorphic = isPolymorphic;
    }

    public string JsonName { get; }
    public string CSharpType { get; }
    public string TypePropName { get; }
    public string DefaultExpr { get; }
    public bool IsPolymorphic { get; }

    public bool Equals(StjCtorParamModel? other)
        => other is not null
            && string.Equals(JsonName, other.JsonName, StringComparison.Ordinal)
            && string.Equals(CSharpType, other.CSharpType, StringComparison.Ordinal)
            && string.Equals(TypePropName, other.TypePropName, StringComparison.Ordinal)
            && string.Equals(DefaultExpr, other.DefaultExpr, StringComparison.Ordinal)
            && IsPolymorphic == other.IsPolymorphic;

    public override bool Equals(object? obj) => obj is StjCtorParamModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(JsonName, CSharpType, TypePropName, DefaultExpr, IsPolymorphic);
}
