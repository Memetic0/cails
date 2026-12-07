namespace Cails.Cli.Dev.Types;

/// <summary>
/// Configuration parameters governing a <c>cails dev</c> hot-reload session.
/// </summary>
public sealed class DevSessionOptions
{
    /// <summary>Gets or sets an explicit port for the frontend dev server (<see langword="null"/> allocates an ephemeral port).</summary>
    public int? Port { get; init; }

    /// <summary>Gets or sets the debounce delay for coalescing C# file watcher save bursts.</summary>
    public TimeSpan WatchDebounce { get; init; } = TimeSpan.FromMilliseconds(60);

    /// <summary>Gets or sets the maximum duration to wait for the frontend dev server HTTP readiness probe.</summary>
    public TimeSpan ServerReadinessTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets or sets an optional path to the temp window-bounds persistence file.</summary>
    public string? WindowBoundsFilePath { get; init; }

    /// <summary>Gets or sets optional extra environment variables passed to the supervised C# host process.</summary>
    public IReadOnlyDictionary<string, string>? ExtraHostEnvironment { get; init; }

    /// <summary>Gets or sets whether OS process-exit/SIGINT/SIGTERM hooks are registered on the supervisor.</summary>
    public bool RegisterOsSignals { get; init; } = true;
}
