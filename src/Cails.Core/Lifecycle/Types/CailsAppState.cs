namespace Cails.Core.Lifecycle.Types;

/// <summary>
/// Represents the deterministic lifecycle states of a Cails desktop application host.
/// </summary>
public enum CailsAppState
{
    /// <summary>
    /// Application host has been constructed but not yet started.
    /// </summary>
    Initialized = 0,

    /// <summary>
    /// Platform event loop has signaled readiness and ready hooks are running.
    /// </summary>
    Ready = 1,

    /// <summary>
    /// Application is actively running its platform event loop.
    /// </summary>
    Running = 2,

    /// <summary>
    /// Shutdown has been initiated and windows/services are tearing down.
    /// </summary>
    Stopping = 3,

    /// <summary>
    /// Application host and DI container have been completely disposed.
    /// </summary>
    Disposed = 4,
}
