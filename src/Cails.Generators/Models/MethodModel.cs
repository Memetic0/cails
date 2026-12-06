using Cails.Generators.Models.Types;

namespace Cails.Generators.Models;

internal sealed class MethodModel : IEquatable<MethodModel>
{
    public MethodModel(
        string cSharpName,
        string exposedName,
        string tsMethodName,
        MethodReturnKind returnKind,
        TypeUsageModel? returnType,
        EquatableArray<ParameterModel> parameters,
        string? docSummary)
    {
        CSharpName = cSharpName;
        ExposedName = exposedName;
        TsMethodName = tsMethodName;
        ReturnKind = returnKind;
        ReturnType = returnType;
        Parameters = parameters;
        DocSummary = docSummary;
    }

    public string CSharpName { get; }
    public string ExposedName { get; }
    public string TsMethodName { get; }
    public MethodReturnKind ReturnKind { get; }
    public TypeUsageModel? ReturnType { get; }
    public EquatableArray<ParameterModel> Parameters { get; }
    public string? DocSummary { get; }

    public bool Equals(MethodModel? other)
        => other is not null
            && string.Equals(CSharpName, other.CSharpName, StringComparison.Ordinal)
            && string.Equals(ExposedName, other.ExposedName, StringComparison.Ordinal)
            && string.Equals(TsMethodName, other.TsMethodName, StringComparison.Ordinal)
            && ReturnKind == other.ReturnKind
            && Equals(ReturnType, other.ReturnType)
            && Parameters.Equals(other.Parameters)
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is MethodModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(CSharpName, ExposedName, TsMethodName, ReturnKind, ReturnType, Parameters, DocSummary);
}
