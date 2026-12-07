using System.Globalization;
using System.Runtime.InteropServices;
using Cails.Cli.Dev;
using Cails.Cli.Dev.Types;
using Cails.Cli.Manifest;
using Cails.Cli.Parsing;
using Cails.Cli.Parsing.Types;

namespace Cails.Cli.Commands;

/// <summary>
/// Implements <c>cails dev [--project &lt;path&gt;] [--port &lt;port&gt;] [--bounds-file &lt;path&gt;]</c>.
/// </summary>
public sealed class DevCommand : ICliCommand
{
    /// <inheritdoc />
    public string Name => "dev";

    /// <inheritdoc />
    public string Description => "Launch frontend HMR dev server + live C# binding sync and bounds-preserving host reload.";

    /// <inheritdoc />
    public async Task<int> ExecuteAsync(CliCommandOptions options, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var loaded = ManifestLocator.Load(options.WorkingDirectory, options.GetValue("project", "p"));
        if (!loaded.IsValid)
        {
            foreach (var err in loaded.Errors) { await stderr.WriteLineAsync(err).ConfigureAwait(false); }
            return 2;
        }

        int? port = null;
        if (options.GetValue("port") is { } portRaw)
        {
            if (!int.TryParse(portRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0 || parsed > 65535)
            {
                await stderr.WriteLineAsync($"Invalid --port value '{portRaw}'. Expected 1-65535.").ConfigureAwait(false);
                return 2;
            }

            port = parsed;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        void OnCancelKeyPress(object? _, ConsoleCancelEventArgs e) { e.Cancel = true; linkedCts.Cancel(); }
        Console.CancelKeyPress += OnCancelKeyPress;
        using var sigTerm = OperatingSystem.IsWindows()
            ? null
            : PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx => { ctx.Cancel = true; linkedCts.Cancel(); });

        try
        {
            var session = new DevSessionOptions
            {
                Port = port,
                WindowBoundsFilePath = options.GetValue("bounds-file"),
            };

            var orchestrator = new DevOrchestrator(loaded, session);
            return await orchestrator.RunAsync(stdout, stderr, linkedCts.Token).ConfigureAwait(false);
        }
        finally
        {
            Console.CancelKeyPress -= OnCancelKeyPress;
        }
    }
}
