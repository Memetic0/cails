using Cails.Core.Lifecycle.Types;

namespace Cails.Core.Lifecycle;

internal sealed class AppStateMachine : IAppStateMachine
{
    private readonly Lock _lock = new();
    private CailsAppState _state = CailsAppState.Initialized;

    public CailsAppState Current
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    public event EventHandler<CailsAppState>? StateChanged;

    public void EnsureState(CailsAppState expected)
    {
        lock (_lock)
        {
            if (_state != expected)
            {
                throw new InvalidOperationException(
                    $"Expected CailsApp state '{expected}', but current state is '{_state}'.");
            }
        }
    }

    public bool TransitionTo(CailsAppState targetState)
    {
        lock (_lock)
        {
            if (_state == CailsAppState.Disposed || _state == targetState)
            {
                return false;
            }

            _state = targetState;
        }

        StateChanged?.Invoke(this, targetState);
        return true;
    }
}
