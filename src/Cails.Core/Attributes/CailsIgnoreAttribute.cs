namespace Cails.Core.Attributes;

/// <summary>
/// Excludes a public method on a <see cref="CailsServiceAttribute"/> class from bridge and TypeScript generation.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CailsIgnoreAttribute : Attribute
{
}
