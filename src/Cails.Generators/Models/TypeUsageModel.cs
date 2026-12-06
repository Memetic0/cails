namespace Cails.Generators.Models;

internal sealed class TypeUsageModel : IEquatable<TypeUsageModel>
{
    public TypeUsageModel(
        string cSharpType,
        string stjTargetType,
        string jsonTypePropertyName,
        string tsType,
        bool isNullable,
        bool isByteBuffer,
        bool isReadOnlyMemoryByte,
        bool isInt64AsString,
        EquatableArray<string> referencedTsNames,
        EquatableArray<string> extraStjTypes,
        bool isPolymorphicUnion = false)
    {
        CSharpType = cSharpType;
        StjTargetType = stjTargetType;
        JsonTypePropertyName = jsonTypePropertyName;
        TsType = tsType;
        IsNullable = isNullable;
        IsByteBuffer = isByteBuffer;
        IsReadOnlyMemoryByte = isReadOnlyMemoryByte;
        IsInt64AsString = isInt64AsString;
        ReferencedTsNames = referencedTsNames;
        ExtraStjTypes = extraStjTypes;
        IsPolymorphicUnion = isPolymorphicUnion;
    }

    public string CSharpType { get; }
    public string StjTargetType { get; }
    public string JsonTypePropertyName { get; }
    public string TsType { get; }
    public bool IsNullable { get; }
    public bool IsByteBuffer { get; }
    public bool IsReadOnlyMemoryByte { get; }
    public bool IsInt64AsString { get; }
    public EquatableArray<string> ReferencedTsNames { get; }
    public EquatableArray<string> ExtraStjTypes { get; }
    public bool IsPolymorphicUnion { get; }

    public bool Equals(TypeUsageModel? other)
        => other is not null
            && string.Equals(CSharpType, other.CSharpType, StringComparison.Ordinal)
            && string.Equals(StjTargetType, other.StjTargetType, StringComparison.Ordinal)
            && string.Equals(JsonTypePropertyName, other.JsonTypePropertyName, StringComparison.Ordinal)
            && string.Equals(TsType, other.TsType, StringComparison.Ordinal)
            && IsNullable == other.IsNullable
            && IsByteBuffer == other.IsByteBuffer
            && IsReadOnlyMemoryByte == other.IsReadOnlyMemoryByte
            && IsInt64AsString == other.IsInt64AsString
            && IsPolymorphicUnion == other.IsPolymorphicUnion
            && ReferencedTsNames.Equals(other.ReferencedTsNames)
            && ExtraStjTypes.Equals(other.ExtraStjTypes);

    public override bool Equals(object? obj) => obj is TypeUsageModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(
            HashCombiner.Combine(CSharpType, StjTargetType, JsonTypePropertyName, TsType),
            HashCombiner.Combine(IsNullable, IsByteBuffer, IsReadOnlyMemoryByte, IsInt64AsString, IsPolymorphicUnion),
            ReferencedTsNames,
            ExtraStjTypes);
}
