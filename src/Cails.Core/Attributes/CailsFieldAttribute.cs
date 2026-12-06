namespace Cails.Core.Attributes;

/// <summary>
/// Assigns an explicit Protobuf field number (1-based) to a DTO property or service method parameter.
/// When omitted, deterministic declaration-order field numbers are assigned at compile time.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, Inherited = false)]
public sealed class CailsFieldAttribute : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="CailsFieldAttribute"/> class.</summary>
    /// <param name="tag">Positive 1-based Protobuf field number.</param>
    public CailsFieldAttribute(int tag)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tag, 1);
        Tag = tag;
    }

    /// <summary>Gets the 1-based Protobuf field tag.</summary>
    public int Tag { get; }
}
