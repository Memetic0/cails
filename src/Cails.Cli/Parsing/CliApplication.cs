using Cails.Cli.Commands;

namespace Cails.Cli.Parsing;

/// <summary>
/// Root <c>cails</c> CLI dispatcher wiring all built-in commands, <c>--help</c>, and <c>--version</c>.
/// </summary>
public sealed class CliApplication
{
    /// <summary>Current Cails CLI version string.</summary>
    public const string Version = "0.1.0";

    private readonly IReadOnlyDictionary<string, ICliCommand> _commands;

    /// <summary>Initializes a new instance of the <see cref="CliApplication"/> class.</summary>
    public CliApplication(IEnumerable<ICliCommand>? commands = null)
    {
        var list = commands?.ToArray() ?? CreateDefaultCommands();
        _commands = list.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Parses <paramref name="args"/> and executes the matching CLI command.</summary>
    public async Task<int> RunAsync(
        IReadOnlyList<string> args,
        TextWriter stdout,
        TextWriter stderr,
        string? workingDirectory = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var parsed = CliTokenizer.Parse(args, workingDirectory);
        if (parsed.Positionals.Count == 0)
        {
            if (parsed.HasFlag("version", "v"))
            {
                await stdout.WriteLineAsync($"cails {Version}").ConfigureAwait(false);
                return 0;
            }

            await WriteHelpAsync(stdout).ConfigureAwait(false);
            return 0;
        }

        var cmdName = parsed.Positionals[0];
        if (string.Equals(cmdName, "help", StringComparison.OrdinalIgnoreCase))
        {
            await WriteHelpAsync(stdout).ConfigureAwait(false);
            return 0;
        }

        if (!_commands.TryGetValue(cmdName, out var command))
        {
            await stderr.WriteLineAsync($"Unknown command '{cmdName}'. Run 'cails --help' for usage.").ConfigureAwait(false);
            return 2;
        }

        var shifted = parsed.ShiftPositional();
        if (shifted.HasFlag("help", "h"))
        {
            await stdout.WriteLineAsync($"cails {command.Name} — {command.Description}").ConfigureAwait(false);
            return 0;
        }

        return await command.ExecuteAsync(shifted, stdout, stderr, ct).ConfigureAwait(false);
    }

    private async Task WriteHelpAsync(TextWriter stdout)
    {
        await stdout.WriteLineAsync($"Cails CLI {Version} — Native C#/.NET 10 Desktop Framework").ConfigureAwait(false);
        await stdout.WriteLineAsync("Usage: cails <command> [options]").ConfigureAwait(false);
        await stdout.WriteLineAsync().ConfigureAwait(false);
        await stdout.WriteLineAsync("Commands:").ConfigureAwait(false);
        foreach (var cmd in _commands.Values.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            await stdout.WriteLineAsync($"  {cmd.Name,-12} {cmd.Description}").ConfigureAwait(false);
        }
    }

    private static ICliCommand[] CreateDefaultCommands() =>
    [
        new InitCommand(),
        new DoctorCommand(),
        new GenerateCommand(),
        new BuildCommand(),
        new PackageCommand(),
        new DevCommand(),
    ];
}
