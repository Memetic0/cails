namespace Cails.Core.Attributes;

/// <summary>
/// Marks a DTO payload type as a strongly-typed Cails event contract for TypeScript binding generation.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class CailsEventAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CailsEventAttribute"/> class.
    /// </summary>
    /// <param name="name">Wire event topic name (e.g., <c>build:progress</c>).</param>
    public CailsEventAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>
    /// Gets the wire event topic name.
    /// </summary>
    public string Name { get; }
}
