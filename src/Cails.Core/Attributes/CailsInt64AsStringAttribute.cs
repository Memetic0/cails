namespace Cails.Core.Attributes;

/// <summary>
/// Instructs Cails binding generation to serialize a 64-bit or 128-bit integer as a JSON/TypeScript string
/// to avoid IEEE-754 53-bit precision loss in JavaScript.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter | AttributeTargets.ReturnValue, Inherited = false)]
public sealed class CailsInt64AsStringAttribute : Attribute
{
}
