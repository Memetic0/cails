using Cails.Generators.Models.Types;

namespace Cails.Generators.Models;

internal sealed class ParameterModel : IEquatable<ParameterModel>
{
    public ParameterModel(
        string name,
        string tsName,
        TypeUsageModel type,
        SpecialParamKind specialKind,
        bool hasDefault,
        string? cSharpDefaultExpr,
        string? docSummary,
        int fieldTag = 0)
    {
        Name = name;
        TsName = tsName;
        Type = type;
        SpecialKind = specialKind;
        HasDefault = hasDefault;
        CSharpDefaultExpr = cSharpDefaultExpr;
        DocSummary = docSummary;
        FieldTag = fieldTag;
    }

    public string Name { get; }
    public string TsName { get; }
    public TypeUsageModel Type { get; }
    public SpecialParamKind SpecialKind { get; }
    public bool HasDefault { get; }
    public string? CSharpDefaultExpr { get; }
    public string? DocSummary { get; }
    public int FieldTag { get; }
    public bool UsesNullSentinel => HasDefault && Type.IsNullable && FieldTag is >= 1 and <= 999;

    public bool Equals(ParameterModel? other)
        => other is not null
            && string.Equals(Name, other.Name, StringComparison.Ordinal)
            && string.Equals(TsName, other.TsName, StringComparison.Ordinal)
            && Type.Equals(other.Type)
            && SpecialKind == other.SpecialKind
            && HasDefault == other.HasDefault
            && FieldTag == other.FieldTag
            && string.Equals(CSharpDefaultExpr, other.CSharpDefaultExpr, StringComparison.Ordinal)
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is ParameterModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(
            HashCombiner.Combine(Name, TsName, Type, SpecialKind, HasDefault),
            HashCombiner.Combine(FieldTag, CSharpDefaultExpr, DocSummary));
}
