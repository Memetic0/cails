using Cails.Core.Lifecycle.Types;

namespace Cails.Core.Lifecycle;

/// <summary>
/// Manages thread-safe lifecycle state transitions for a Cails application host.
/// </summary>
public interface IAppStateMachine
{
    /// <summary>
    /// Gets the current application lifecycle state.
    /// </summary>
    CailsAppState Current { get; }

    /// <summary>
    /// Raised whenever <see cref="Current"/> transitions to a new state.
    /// </summary>
    event EventHandler<CailsAppState>? StateChanged;

    /// <summary>
    /// Verifies that <see cref="Current"/> equals <paramref name="expected"/>, throwing otherwise.
    /// </summary>
    /// <param name="expected">The expected lifecycle state.</param>
    void EnsureState(CailsAppState expected);

    /// <summary>
    /// Transitions the state machine to <paramref name="targetState"/> if not already disposed or in that state.
    /// </summary>
    /// <param name="targetState">The target lifecycle state.</param>
    /// <returns><see langword="true"/> if a transition occurred.</returns>
    bool TransitionTo(CailsAppState targetState);
}
