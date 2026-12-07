using Cails.Cli.Parsing.Types;

namespace Cails.Cli.Parsing;

/// <summary>
/// Deterministic zero-reflection command-line tokenizer supporting <c>--flag</c>, <c>--opt=value</c>,
/// <c>--opt value</c>, and short options (<c>-t</c>, <c>-o</c>, <c>-c</c>, <c>-h</c>).
/// </summary>
public static class CliTokenizer
{
    private static readonly HashSet<string> ValueOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "t", "template",
        "pm", "package-manager",
        "p", "project",
        "o", "output",
        "c", "configuration",
        "r", "rid", "runtime",
        "port",
        "id", "identifier",
        "cails-root",
        "bounds-file",
        "cwd",
        "f", "format",
        "b", "binary",
        "arch",
        "icon",
        "description",
    };

    /// <summary>Tokenizes raw command-line arguments into <see cref="CliCommandOptions"/>.</summary>
    public static CliCommandOptions Parse(IReadOnlyList<string> args, string? workingDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(args);

        var positionals = new List<string>();
        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var literalMode = false;

        for (var i = 0; i < args.Count; i++)
        {
            var token = args[i];
            if (literalMode)
            {
                positionals.Add(token);
                continue;
            }

            if (string.Equals(token, "--", StringComparison.Ordinal))
            {
                literalMode = true;
                continue;
            }

            if (token.StartsWith("--", StringComparison.Ordinal) && token.Length > 2)
            {
                var body = token[2..];
                var eqIdx = body.IndexOf('=', StringComparison.Ordinal);
                if (eqIdx > 0)
                {
                    var key = body[..eqIdx];
                    values[key] = body[(eqIdx + 1)..];
                    continue;
                }

                var isSubcommandVersion = string.Equals(body, "version", StringComparison.OrdinalIgnoreCase)
                    && positionals.Count > 0
                    && i + 1 < args.Count
                    && !args[i + 1].StartsWith('-');

                if ((ValueOptions.Contains(body) || isSubcommandVersion) && i + 1 < args.Count)
                {
                    values[body] = args[++i];
                }
                else
                {
                    flags.Add(body);
                }

                continue;
            }

            if (token.StartsWith('-') && token.Length > 1 && !char.IsDigit(token[1]))
            {
                var shortKey = token[1..];
                var eqIdx = shortKey.IndexOf('=', StringComparison.Ordinal);
                if (eqIdx > 0)
                {
                    values[shortKey[..eqIdx]] = shortKey[(eqIdx + 1)..];
                    continue;
                }

                if (ValueOptions.Contains(shortKey) && i + 1 < args.Count)
                {
                    values[shortKey] = args[++i];
                }
                else
                {
                    flags.Add(shortKey);
                }

                continue;
            }

            positionals.Add(token);
        }

        var cwd = values.TryGetValue("cwd", out var explicitCwd) && !string.IsNullOrWhiteSpace(explicitCwd)
            ? Path.GetFullPath(explicitCwd)
            : string.IsNullOrWhiteSpace(workingDirectory)
                ? Environment.CurrentDirectory
                : Path.GetFullPath(workingDirectory);

        return new CliCommandOptions(positionals, flags, values, cwd);
    }
}
