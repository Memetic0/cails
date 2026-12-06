namespace Cails.Generators.Models;

internal sealed class EventContractModel : IEquatable<EventContractModel>
{
    public EventContractModel(
        string eventName,
        string pascalAlias,
        TypeUsageModel payloadType,
        EquatableArray<DtoTypeModel> dtos,
        EquatableArray<StjTypeDescriptorModel> stjTypes,
        string? docSummary,
        bool isMediatorNotification = false)
    {
        EventName = eventName;
        PascalAlias = pascalAlias;
        PayloadType = payloadType;
        Dtos = dtos;
        StjTypes = stjTypes;
        DocSummary = docSummary;
        IsMediatorNotification = isMediatorNotification;
    }

    public string EventName { get; }
    public string PascalAlias { get; }
    public TypeUsageModel PayloadType { get; }
    public EquatableArray<DtoTypeModel> Dtos { get; }
    public EquatableArray<StjTypeDescriptorModel> StjTypes { get; }
    public string? DocSummary { get; }
    public bool IsMediatorNotification { get; }

    public bool Equals(EventContractModel? other)
        => other is not null
            && string.Equals(EventName, other.EventName, StringComparison.Ordinal)
            && string.Equals(PascalAlias, other.PascalAlias, StringComparison.Ordinal)
            && PayloadType.Equals(other.PayloadType)
            && Dtos.Equals(other.Dtos)
            && StjTypes.Equals(other.StjTypes)
            && IsMediatorNotification == other.IsMediatorNotification
            && string.Equals(DocSummary, other.DocSummary, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is EventContractModel other && Equals(other);

    public override int GetHashCode()
        => HashCombiner.Combine(
            HashCombiner.Combine(EventName, PascalAlias, PayloadType, Dtos, StjTypes),
            HashCombiner.Combine(DocSummary, IsMediatorNotification));
}
