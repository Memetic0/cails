namespace Cails.Generators.Models;

internal sealed class StjObjectPropModel : IEquatable<StjObjectPropModel>
{
    public StjObjectPropModel(
        string cSharpName,
        string jsonName,
        string cSharpType,
        string typePropName,
        bool isSettable,
        bool matchedByCtor,
        bool isPolymorphic = false)
    {
        CSharpName = cSharpName;
        JsonName = jsonName;
        CSharpType = cSharpType;
        TypePropName = typePropName;
        IsSettable = isSettable;
        MatchedByCtor = matchedByCtor;
        IsPolymorphic = isPolymorphic;
    }

    public string CSharpName { get; }
    public string JsonName { get; }
    public string CSharpType { get; }
    public string TypePropName { get; }
    public bool IsSettable { get; }
    public bool MatchedByCtor { get; }
    public bool IsPolymorphic { get; }

    public bool Equals(StjObjectPropModel? other)
        => other is not null
            && string.Equals(CSharpName, other.CSharpName, StringComparison.Ordinal)
            && string.Equals(JsonName, other.JsonName, StringComparison.Ordinal)
            && string.Equals(CSharpType, other.CSharpType, StringComparison.Ordinal)
            && string.Equals(TypePropName, other.TypePropName, StringComparison.Ordinal)
            && IsSettable == other.IsSettable
            && MatchedByCtor == other.MatchedByCtor
            && IsPolymorphic == other.IsPolymorphic;

    public override bool Equals(object? obj) => obj is StjObjectPropModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(CSharpName, JsonName, CSharpType, TypePropName, IsSettable, MatchedByCtor, IsPolymorphic);
}
