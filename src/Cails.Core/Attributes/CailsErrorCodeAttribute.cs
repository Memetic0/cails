namespace Cails.Core.Attributes;

/// <summary>
/// Associates a strongly-typed wire error code with a <see cref="Exceptions.CailsException"/> subclass.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CailsErrorCodeAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CailsErrorCodeAttribute"/> class.
    /// </summary>
    /// <param name="code">Machine-readable error code emitted in TypeScript bindings.</param>
    public CailsErrorCodeAttribute(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    /// <summary>
    /// Gets the machine-readable error code.
    /// </summary>
    public string Code { get; }
}
