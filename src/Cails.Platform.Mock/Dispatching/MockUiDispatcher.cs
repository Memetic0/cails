using System.Threading.Channels;
using Cails.Platform.Abstractions.Dispatching;

namespace Cails.Platform.Mock.Dispatching;

/// <summary>
/// Deterministic UI-thread message pump simulator backed by a dedicated OS thread.
/// </summary>
public sealed class MockUiDispatcher : IUiDispatcher, IDisposable
{
    private readonly Channel<Action> _queue = Channel.CreateUnbounded<Action>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false,
        AllowSynchronousContinuations = false,
    });

    private readonly Thread _uiThread;
    private readonly ManualResetEventSlim _threadStarted = new(false);
    private int _uiThreadId;
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="MockUiDispatcher"/> class.
    /// </summary>
    /// <param name="strictThreadCheck">Whether off-thread UI access throws <see cref="InvalidOperationException"/>.</param>
    public MockUiDispatcher(bool strictThreadCheck = true)
    {
        StrictThreadCheck = strictThreadCheck;
        _uiThread = new Thread(PumpLoop)
        {
            Name = "Cails.Mock.UiThread",
            IsBackground = true,
        };
        _uiThread.Start();
        _threadStarted.Wait();
    }

    /// <summary>
    /// Gets a value indicating whether off-thread UI access throws <see cref="InvalidOperationException"/>.
    /// </summary>
    public bool StrictThreadCheck { get; }

    /// <inheritdoc />
    public int UiThreadId => Volatile.Read(ref _uiThreadId);

    /// <inheritdoc />
    public bool CheckAccess() => Environment.CurrentManagedThreadId == UiThreadId;

    /// <inheritdoc />
    public void VerifyAccess()
    {
        if (StrictThreadCheck && !CheckAccess())
        {
            throw new InvalidOperationException(
                $"Cross-thread UI access violation: expected UI thread {UiThreadId}, but invoked on thread {Environment.CurrentManagedThreadId}.");
        }
    }

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        _queue.Writer.TryWrite(action);
    }

    /// <inheritdoc />
    public async ValueTask InvokeAsync(Action action, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        _ = await InvokeAsync(() =>
        {
            action();
            return true;
        }, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask<T> InvokeAsync<T>(Func<T> func, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(func);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (ct.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<T>(ct);
        }

        if (CheckAccess())
        {
            return ValueTask.FromResult(func());
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reg = ct.CanBeCanceled
            ? ct.Register(static state =>
            {
                var (completion, token) = ((TaskCompletionSource<T>, CancellationToken))state!;
                completion.TrySetCanceled(token);
            }, (tcs, ct))
            : default;

        if (!_queue.Writer.TryWrite(() => ExecuteQueued(func, tcs, reg, ct)))
        {
            reg.Dispose();
            return ValueTask.FromException<T>(new ObjectDisposedException(nameof(MockUiDispatcher)));
        }

        return new ValueTask<T>(tcs.Task);
    }

    /// <inheritdoc />
    public async ValueTask InvokeAsync(Func<CancellationToken, ValueTask> asyncAction, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(asyncAction);
        var innerTask = await InvokeAsync(() => asyncAction(ct), ct).ConfigureAwait(false);
        await innerTask.ConfigureAwait(false);
    }

    private static void ExecuteQueued<T>(
        Func<T> func,
        TaskCompletionSource<T> tcs,
        CancellationTokenRegistration registration,
        CancellationToken ct)
    {
        try
        {
            if (ct.IsCancellationRequested)
            {
                tcs.TrySetCanceled(ct);
                return;
            }

            tcs.TrySetResult(func());
        }
        catch (Exception ex)
        {
            tcs.TrySetException(ex);
        }
        finally
        {
            registration.Dispose();
        }
    }

    private void PumpLoop()
    {
        Volatile.Write(ref _uiThreadId, Environment.CurrentManagedThreadId);
        _threadStarted.Set();

        var reader = _queue.Reader;
        while (reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
        {
            while (reader.TryRead(out var work))
            {
                work();
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _queue.Writer.TryComplete();
        if (!CheckAccess() && _uiThread.IsAlive)
        {
            _uiThread.Join(TimeSpan.FromSeconds(5));
        }

        _threadStarted.Dispose();
    }
}
