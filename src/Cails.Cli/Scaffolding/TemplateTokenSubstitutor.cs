using System.Text;

namespace Cails.Cli.Scaffolding;

/// <summary>
/// Deterministic placeholder token replacement engine for Cails project templates.
/// </summary>
public static class TemplateTokenSubstitutor
{
    /// <summary>Replaces all <c>{{Token}}</c> placeholders present in <paramref name="templateText"/>.</summary>
    public static string Substitute(string templateText, IReadOnlyDictionary<string, string> tokens)
    {
        ArgumentNullException.ThrowIfNull(templateText);
        ArgumentNullException.ThrowIfNull(tokens);

        var sb = new StringBuilder(templateText);
        foreach (var (key, value) in tokens)
        {
            sb.Replace("{{" + key + "}}", value);
        }

        return sb.ToString();
    }

    /// <summary>Converts a project name into a valid C# namespace/identifier.</summary>
    public static string ToCSharpIdentifier(string projectName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);

        var sb = new StringBuilder(projectName.Length);
        var upperNext = true;
        foreach (var ch in projectName)
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (sb.Length == 0 && char.IsDigit(ch))
                {
                    sb.Append('_');
                }

                sb.Append(upperNext ? char.ToUpperInvariant(ch) : ch);
                upperNext = false;
            }
            else
            {
                upperNext = true;
            }
        }

        return sb.Length > 0 ? sb.ToString() : "CailsApp";
    }

    /// <summary>Converts a project name into a lowercase kebab-case slug suitable for npm/Angular package names.</summary>
    public static string ToPackageSlug(string projectName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);

        var sb = new StringBuilder(projectName.Length);
        var prevDash = true;
        foreach (var ch in projectName)
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (char.IsUpper(ch) && sb.Length > 0 && !prevDash)
                {
                    sb.Append('-');
                }

                sb.Append(char.ToLowerInvariant(ch));
                prevDash = false;
            }
            else if (!prevDash)
            {
                sb.Append('-');
                prevDash = true;
            }
        }

        var slug = sb.ToString().Trim('-');
        if (slug.Length == 0 || !char.IsLetter(slug[0]))
        {
            slug = "cails-" + (slug.Length == 0 ? "app" : slug);
        }

        return slug;
    }
}
