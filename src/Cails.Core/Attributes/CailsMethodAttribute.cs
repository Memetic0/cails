namespace Cails.Core.Attributes;

/// <summary>
/// Customizes the exposed TypeScript method name for a public method on a <see cref="CailsServiceAttribute"/> class.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CailsMethodAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CailsMethodAttribute"/> class.
    /// </summary>
    /// <param name="name">The custom method name exposed over the JS bridge.</param>
    public CailsMethodAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>
    /// Gets the custom method name exposed over the JS bridge.
    /// </summary>
    public string Name { get; }
}
