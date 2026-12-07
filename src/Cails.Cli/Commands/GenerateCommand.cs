using System.Diagnostics;
using Cails.Cli.Bindings;
using Cails.Cli.Manifest;
using Cails.Cli.Parsing;
using Cails.Cli.Parsing.Types;
using Cails.Cli.Scaffolding;

namespace Cails.Cli.Commands;

/// <summary>
/// Implements <c>cails generate bindings [--project &lt;path&gt;]</c> refreshing TypeScript and <c>.proto</c> bindings.
/// </summary>
public sealed class GenerateCommand : ICliCommand
{
    /// <inheritdoc />
    public string Name => "generate";

    /// <inheritdoc />
    public string Description => "Generate TypeScript and Protobuf bindings (cails generate bindings).";

    /// <inheritdoc />
    public async Task<int> ExecuteAsync(CliCommandOptions options, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var target = options.Positionals.Count > 0 ? options.Positionals[0] : string.Empty;
        if (!string.Equals(target, "bindings", StringComparison.OrdinalIgnoreCase))
        {
            await stderr.WriteLineAsync("Usage: cails generate bindings [--project <path>]").ConfigureAwait(false);
            return 2;
        }

        var loaded = ManifestLocator.Load(options.WorkingDirectory, options.GetValue("project", "p"));
        if (!loaded.IsValid || loaded.Manifest is null)
        {
            foreach (var err in loaded.Errors)
            {
                await stderr.WriteLineAsync(err).ConfigureAwait(false);
            }

            return 2;
        }

        var sw = Stopwatch.StartNew();
        var csprojPath = Path.GetFullPath(Path.Combine(loaded.ProjectRoot, loaded.Manifest.Backend!.Project));
        var frontendDir = Path.GetFullPath(Path.Combine(loaded.ProjectRoot, loaded.Manifest.Frontend!.Dir));
        var bindingsOut = Path.GetFullPath(Path.Combine(loaded.ProjectRoot, loaded.Manifest.Frontend.BindingsOutDir));
        ProjectScaffolder.SyncVendoredRuntimeIfPresent(frontendDir);
        var changed = RoslynProjectBindingsGenerator.Generate(csprojPath, bindingsOut, ct: ct);
        sw.Stop();

        await stdout.WriteLineAsync(
            $"Generated bindings in '{bindingsOut}' ({changed} file(s) changed) in {sw.ElapsedMilliseconds} ms.").ConfigureAwait(false);
        return 0;
    }
}
