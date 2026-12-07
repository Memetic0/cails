namespace Cails.Cli.Parsing.Types;

/// <summary>
/// Parsed command-line arguments consisting of positional tokens, boolean flags, and keyed options.
/// </summary>
public sealed class CliCommandOptions
{
    /// <summary>Initializes a new instance of the <see cref="CliCommandOptions"/> class.</summary>
    public CliCommandOptions(
        IReadOnlyList<string> positionals,
        IReadOnlySet<string> flags,
        IReadOnlyDictionary<string, string> values,
        string workingDirectory)
    {
        Positionals = positionals ?? throw new ArgumentNullException(nameof(positionals));
        Flags = flags ?? throw new ArgumentNullException(nameof(flags));
        Values = values ?? throw new ArgumentNullException(nameof(values));
        WorkingDirectory = workingDirectory ?? throw new ArgumentNullException(nameof(workingDirectory));
    }

    /// <summary>Gets positional arguments in appearance order (excluding command name when shifted).</summary>
    public IReadOnlyList<string> Positionals { get; }

    /// <summary>Gets boolean flags present on the command line (normalized without leading dashes).</summary>
    public IReadOnlySet<string> Flags { get; }

    /// <summary>Gets key-value option assignments (normalized without leading dashes).</summary>
    public IReadOnlyDictionary<string, string> Values { get; }

    /// <summary>Gets the effective working directory for command execution.</summary>
    public string WorkingDirectory { get; }

    /// <summary>Returns <see langword="true"/> if any of the specified flag names is present.</summary>
    public bool HasFlag(params string[] names)
        => names.Any(n => Flags.Contains(n));

    /// <summary>Gets the first matching option value among <paramref name="names"/>, or <see langword="null"/>.</summary>
    public string? GetValue(params string[] names)
    {
        foreach (var name in names)
        {
            if (Values.TryGetValue(name, out var val))
            {
                return val;
            }
        }

        return null;
    }

    /// <summary>Returns a copy with the first positional token removed.</summary>
    public CliCommandOptions ShiftPositional()
        => Positionals.Count == 0
            ? this
            : new CliCommandOptions(Positionals.Skip(1).ToArray(), Flags, Values, WorkingDirectory);
}
