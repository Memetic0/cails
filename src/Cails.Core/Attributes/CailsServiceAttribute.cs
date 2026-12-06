namespace Cails.Core.Attributes;

/// <summary>
/// Marks a C# service class for Roslyn AOT dispatcher and TypeScript binding generation.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CailsServiceAttribute : Attribute
{
    /// <summary>
    /// Gets or sets an optional override name exposed to TypeScript bindings.
    /// </summary>
    public string? Name { get; set; }
}
