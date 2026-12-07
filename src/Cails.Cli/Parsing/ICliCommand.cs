using Cails.Cli.Parsing.Types;

namespace Cails.Cli.Parsing;

/// <summary>
/// Contract implemented by every top-level <c>cails</c> CLI subcommand.
/// </summary>
public interface ICliCommand
{
    /// <summary>Gets the primary subcommand token (e.g., <c>init</c>, <c>doctor</c>, <c>dev</c>).</summary>
    string Name { get; }

    /// <summary>Gets the concise one-line usage description displayed in <c>cails --help</c>.</summary>
    string Description { get; }

    /// <summary>Executes the subcommand and returns an OS process exit code (<c>0</c> on success).</summary>
    Task<int> ExecuteAsync(CliCommandOptions options, TextWriter stdout, TextWriter stderr, CancellationToken ct);
}
