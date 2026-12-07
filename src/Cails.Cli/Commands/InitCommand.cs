using Cails.Cli.Manifest;
using Cails.Cli.Parsing;
using Cails.Cli.Parsing.Types;
using Cails.Cli.Scaffolding;
using Cails.Cli.Scaffolding.Types;

namespace Cails.Cli.Commands;

/// <summary>
/// Implements <c>cails init [name] -t &lt;template&gt; [--pm npm|pnpm|bun|yarn]</c> project scaffolding.
/// </summary>
public sealed class InitCommand : ICliCommand
{
    /// <inheritdoc />
    public string Name => "init";

    /// <inheritdoc />
    public string Description => "Scaffold a new Cails desktop project (react-ts, vue-ts, angular-ts, svelte-ts, solid-ts, vanilla-ts).";

    /// <inheritdoc />
    public async Task<int> ExecuteAsync(CliCommandOptions options, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var projectName = options.Positionals.Count > 0 ? options.Positionals[0] : "MyCailsApp";
        var templateRaw = options.GetValue("template", "t") ?? "react-ts";
        if (!PackageManagerProfile.TryParseTemplate(templateRaw, out var template))
        {
            await stderr.WriteLineAsync(
                $"Unknown template '{templateRaw}'. Supported templates: react-ts, vue-ts, angular-ts, svelte-ts, solid-ts, vanilla-ts.").ConfigureAwait(false);
            return 2;
        }

        var pmRaw = options.GetValue("pm", "package-manager") ?? "pnpm";
        if (!PackageManagerProfile.TryParseKind(pmRaw, out var pm))
        {
            await stderr.WriteLineAsync(
                $"Unknown package manager '{pmRaw}'. Supported values: npm, pnpm, bun, yarn.").ConfigureAwait(false);
            return 2;
        }

        var outputDir = options.GetValue("output", "o") is { } explicitDir
            ? Path.GetFullPath(Path.Combine(options.WorkingDirectory, explicitDir))
            : Path.GetFullPath(Path.Combine(options.WorkingDirectory, projectName));

        var appId = options.GetValue("id", "identifier");
        if (!string.IsNullOrWhiteSpace(appId) && !ManifestValidator.IsValidIdentifier(appId))
        {
            await stderr.WriteLineAsync(
                $"Invalid application identifier '{appId}'. Expected a reverse-DNS identifier (e.g., 'com.example.myapp').").ConfigureAwait(false);
            return 2;
        }

        var cailsRoot = options.GetValue("cails-root") ?? Environment.GetEnvironmentVariable("CAILS_REPO_ROOT");

        var scaffoldOptions = new ScaffoldProjectOptions(projectName, outputDir, template, pm, appId, cailsRoot);
        ProjectScaffolder.Scaffold(scaffoldOptions, ct);

        var slug = PackageManagerProfile.GetTemplateSlug(template);
        await stdout.WriteLineAsync($"Scaffolded Cails project '{projectName}' ({slug}, pm={pmRaw}) at '{outputDir}'.").ConfigureAwait(false);
        return 0;
    }
}
