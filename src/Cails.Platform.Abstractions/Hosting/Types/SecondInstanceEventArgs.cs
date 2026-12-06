namespace Cails.Platform.Abstractions.Hosting.Types;

/// <summary>
/// Event payload raised when a second instance of a single-instance application forwards launch arguments.
/// </summary>
public sealed class SecondInstanceEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SecondInstanceEventArgs"/> class.
    /// </summary>
    /// <param name="arguments">Command-line arguments passed to the secondary launch.</param>
    /// <param name="workingDirectory">Working directory of the secondary launch.</param>
    public SecondInstanceEventArgs(IReadOnlyList<string> arguments, string workingDirectory)
    {
        Arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        WorkingDirectory = workingDirectory ?? throw new ArgumentNullException(nameof(workingDirectory));
    }

    /// <summary>
    /// Gets the command-line arguments forwarded from the secondary process.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>
    /// Gets the working directory of the secondary process.
    /// </summary>
    public string WorkingDirectory { get; }
}
