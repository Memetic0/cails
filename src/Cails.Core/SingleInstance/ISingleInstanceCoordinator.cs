using Cails.Platform.Abstractions.Hosting.Types;

namespace Cails.Core.SingleInstance;

/// <summary>
/// Coordinates single-instance ownership and zero-TCP-port argument forwarding across process launches.
/// </summary>
public interface ISingleInstanceCoordinator : IAsyncDisposable
{
    /// <summary>
    /// Gets a value indicating whether this coordinator currently holds primary process ownership.
    /// </summary>
    bool IsPrimary { get; }

    /// <summary>
    /// Raised on the primary instance when a secondary launch forwards CLI arguments.
    /// </summary>
    event EventHandler<SecondInstanceEventArgs>? SecondInstanceReceived;

    /// <summary>
    /// Attempts to claim primary ownership, or forwards arguments to the existing primary instance.
    /// </summary>
    /// <param name="arguments">Command-line arguments of the launching process.</param>
    /// <param name="workingDirectory">Working directory of the launching process.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when primary ownership was acquired; otherwise <see langword="false"/>.</returns>
    Task<bool> TryAcquireOrForwardAsync(
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken ct = default);
}
