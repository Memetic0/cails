using Cails.Generators.Diagnostics.Types;

namespace Cails.Generators.Models;

internal sealed class ServiceModel : IEquatable<ServiceModel>
{
    public ServiceModel(
        string cSharpFullType,
        string serviceName,
        EquatableArray<MethodModel> methods,
        EquatableArray<DtoTypeModel> dtos,
        EquatableArray<StjTypeDescriptorModel> stjTypes,
        EquatableArray<DiagnosticReportInfo> diagnostics,
        string? docSummary)
    {
        CSharpFullType = cSharpFullType;
        ServiceName = serviceName;
        Methods = methods;
        Dtos = dtos;
        StjTypes = stjTypes;
        Diagnostics = diagnostics;
        DocSummary = docSummary;
    }

    public string CSharpFullType { get; }
    public string ServiceName { get; }
    public EquatableArray<MethodModel> Methods { get; }
    public EquatableArray<DtoTypeModel> Dtos { get; }
    public EquatableArray<StjTypeDescriptorModel> StjTypes { get; }
    public EquatableArray<DiagnosticReportInfo> Diagnostics { get; }
    public string? DocSummary { get; }

    public bool Equals(ServiceModel? other)
        => other is not null
            && string.Equals(CSharpFullType, other.CSharpFullType, StringComparison.Ordinal)
            && string.Equals(ServiceName, other.ServiceName, StringComparison.Ordinal)
            && Methods.Equals(other.Methods)
            && Dtos.Equals(other.Dtos)
            && StjTypes.Equals(other.StjTypes)
            && Diagnostics.Equals(other.Diagnostics)
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is ServiceModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(CSharpFullType, ServiceName, Methods, Dtos, StjTypes, Diagnostics, DocSummary);
}
