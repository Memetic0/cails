namespace Cails.Generators.Models;

internal sealed class ReferencedContractsModel : IEquatable<ReferencedContractsModel>
{
    public static readonly ReferencedContractsModel Empty = new(
        EquatableArray<ErrorContractModel>.Empty,
        EquatableArray<EventContractModel>.Empty);

    public ReferencedContractsModel(
        EquatableArray<ErrorContractModel> errors,
        EquatableArray<EventContractModel> events)
    {
        Errors = errors;
        Events = events;
    }

    public EquatableArray<ErrorContractModel> Errors { get; }
    public EquatableArray<EventContractModel> Events { get; }

    public bool Equals(ReferencedContractsModel? other)
        => other is not null && Errors.Equals(other.Errors) && Events.Equals(other.Events);

    public override bool Equals(object? obj) => obj is ReferencedContractsModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(Errors, Events);
}
