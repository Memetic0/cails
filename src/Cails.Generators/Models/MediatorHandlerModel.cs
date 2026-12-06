using Cails.Generators.Models.Types;

namespace Cails.Generators.Models;

internal sealed class MediatorHandlerModel : IEquatable<MediatorHandlerModel>
{
    public MediatorHandlerModel(
        MediatorHandlerKind kind,
        string handlerFullType,
        string messageFullType,
        string responseFullType)
    {
        Kind = kind;
        HandlerFullType = handlerFullType;
        MessageFullType = messageFullType;
        ResponseFullType = responseFullType;
    }

    public MediatorHandlerKind Kind { get; }
    public string HandlerFullType { get; }
    public string MessageFullType { get; }
    public string ResponseFullType { get; }

    public bool Equals(MediatorHandlerModel? other)
        => other is not null
            && Kind == other.Kind
            && string.Equals(HandlerFullType, other.HandlerFullType, StringComparison.Ordinal)
            && string.Equals(MessageFullType, other.MessageFullType, StringComparison.Ordinal)
            && string.Equals(ResponseFullType, other.ResponseFullType, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is MediatorHandlerModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(Kind, HandlerFullType, MessageFullType, ResponseFullType);
}
