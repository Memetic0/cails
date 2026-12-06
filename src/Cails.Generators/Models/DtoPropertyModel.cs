namespace Cails.Generators.Models;

internal sealed class DtoPropertyModel : IEquatable<DtoPropertyModel>
{
    public DtoPropertyModel(string cSharpName, string jsonName, TypeUsageModel type, bool isOptional, string? docSummary)
    {
        CSharpName = cSharpName;
        JsonName = jsonName;
        Type = type;
        IsOptional = isOptional;
        DocSummary = docSummary;
    }

    public string CSharpName { get; }
    public string JsonName { get; }
    public TypeUsageModel Type { get; }
    public bool IsOptional { get; }
    public string? DocSummary { get; }

    public bool Equals(DtoPropertyModel? other)
        => other is not null
            && string.Equals(CSharpName, other.CSharpName, StringComparison.Ordinal)
            && string.Equals(JsonName, other.JsonName, StringComparison.Ordinal)
            && Type.Equals(other.Type)
            && IsOptional == other.IsOptional
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is DtoPropertyModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(CSharpName, JsonName, Type, IsOptional, DocSummary);
}
