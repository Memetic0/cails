namespace Cails.Cli.Processes.Types;

/// <summary>
/// Configuration parameters for launching a supervised child process under <see cref="ProcessTreeSupervisor"/>.
/// </summary>
public sealed class SupervisedProcessOptions
{
    /// <summary>Gets or sets a human-readable process label for logs.</summary>
    public required string Label { get; init; }

    /// <summary>Gets or sets the executable name or path.</summary>
    public required string FileName { get; init; }

    /// <summary>Gets or sets command-line arguments passed to the executable when <see cref="ArgumentList"/> is not set.</summary>
    public string Arguments { get; init; } = string.Empty;

    /// <summary>Gets or sets argv-safe argument values passed via <see cref="System.Diagnostics.ProcessStartInfo.ArgumentList"/>.</summary>
    public IReadOnlyList<string>? ArgumentList { get; init; }

    /// <summary>Gets or sets the working directory for the child process.</summary>
    public required string WorkingDirectory { get; init; }

    /// <summary>Gets or sets optional environment variables injected into the child process.</summary>
    public IReadOnlyDictionary<string, string>? EnvironmentVariables { get; init; }

    /// <summary>Gets or sets an optional writer receiving redirected standard output lines.</summary>
    public TextWriter? StandardOutput { get; init; }

    /// <summary>Gets or sets an optional writer receiving redirected standard error lines.</summary>
    public TextWriter? StandardError { get; init; }
}
