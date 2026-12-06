namespace Cails.Generators.Models;

internal sealed class CombinedGenerationModel : IEquatable<CombinedGenerationModel>
{
    public CombinedGenerationModel(
        string assemblyName,
        EquatableArray<ServiceModel> services,
        EquatableArray<ErrorContractModel> errors,
        EquatableArray<EventContractModel> events,
        EquatableArray<MediatorHandlerModel> mediatorHandlers = default)
    {
        AssemblyName = assemblyName;
        Services = services;
        Errors = errors;
        Events = events;
        MediatorHandlers = mediatorHandlers;
    }

    public string AssemblyName { get; }
    public EquatableArray<ServiceModel> Services { get; }
    public EquatableArray<ErrorContractModel> Errors { get; }
    public EquatableArray<EventContractModel> Events { get; }
    public EquatableArray<MediatorHandlerModel> MediatorHandlers { get; }

    public bool Equals(CombinedGenerationModel? other)
        => other is not null
            && string.Equals(AssemblyName, other.AssemblyName, StringComparison.Ordinal)
            && Services.Equals(other.Services)
            && Errors.Equals(other.Errors)
            && Events.Equals(other.Events)
            && MediatorHandlers.Equals(other.MediatorHandlers);

    public override bool Equals(object? obj) => obj is CombinedGenerationModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(AssemblyName, Services, Errors, Events, MediatorHandlers);
}
