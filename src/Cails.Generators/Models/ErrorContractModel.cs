namespace Cails.Generators.Models;

internal sealed class ErrorContractModel : IEquatable<ErrorContractModel>
{
    public ErrorContractModel(
        string code,
        string exceptionTypeName,
        TypeUsageModel? detailsType,
        EquatableArray<DtoTypeModel> dtos,
        EquatableArray<StjTypeDescriptorModel> stjTypes,
        string? docSummary)
    {
        Code = code;
        ExceptionTypeName = exceptionTypeName;
        DetailsType = detailsType;
        Dtos = dtos;
        StjTypes = stjTypes;
        DocSummary = docSummary;
    }

    public string Code { get; }
    public string ExceptionTypeName { get; }
    public TypeUsageModel? DetailsType { get; }
    public EquatableArray<DtoTypeModel> Dtos { get; }
    public EquatableArray<StjTypeDescriptorModel> StjTypes { get; }
    public string? DocSummary { get; }

    public bool Equals(ErrorContractModel? other)
        => other is not null
            && string.Equals(Code, other.Code, StringComparison.Ordinal)
            && string.Equals(ExceptionTypeName, other.ExceptionTypeName, StringComparison.Ordinal)
            && Equals(DetailsType, other.DetailsType)
            && Dtos.Equals(other.Dtos)
            && StjTypes.Equals(other.StjTypes)
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is ErrorContractModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(Code, ExceptionTypeName, DetailsType, Dtos, StjTypes, DocSummary);
}
