namespace Cails.Core.Mediator.Types;

/// <summary>
/// Represents a void result for Mediator commands that return no value.
/// </summary>
public readonly record struct Unit
{
    /// <summary>Gets the singleton <see cref="Unit"/> value.</summary>
    public static readonly Unit Value;
}
