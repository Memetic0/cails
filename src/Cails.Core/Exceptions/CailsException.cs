namespace Cails.Core.Exceptions;

/// <summary>
/// Structured application exception translated automatically into a typed <c>CailsError</c> on the JavaScript side.
/// </summary>
public class CailsException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CailsException"/> class.
    /// </summary>
    /// <param name="code">Machine-readable error code.</param>
    /// <param name="message">Human-readable error message.</param>
    /// <param name="details">Optional structured details payload.</param>
    /// <param name="innerException">Optional inner exception.</param>
    public CailsException(
        string code,
        string message,
        object? details = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
        Details = details;
    }

    /// <summary>
    /// Gets the machine-readable error code propagated to JavaScript.
    /// </summary>
    public string Code { get; }

    /// <summary>
    /// Gets optional structured diagnostic details.
    /// </summary>
    public object? Details { get; }
}
