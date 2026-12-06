using System.Collections.Concurrent;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Windows.Interop;

namespace Cails.Platform.Windows.Dispatching;

/// <summary>
/// Win32 STA UI thread <see cref="IUiDispatcher"/> using <c>PostMessageW</c> wake-up signals.
/// </summary>
public sealed class WindowsUiDispatcher : IUiDispatcher
{
    private readonly ConcurrentQueue<Action> _queue = new();
    private int _uiThreadId;
    private nint _messageHwnd;

    internal void BindCurrentThread(nint messageHwnd)
    {
        Volatile.Write(ref _uiThreadId, Environment.CurrentManagedThreadId);
        Volatile.Write(ref _messageHwnd, messageHwnd);
    }

    /// <inheritdoc />
    public int UiThreadId => Volatile.Read(ref _uiThreadId);

    /// <inheritdoc />
    public bool CheckAccess() => Environment.CurrentManagedThreadId == UiThreadId;

    /// <inheritdoc />
    public void VerifyAccess()
    {
        if (!CheckAccess())
        {
            throw new InvalidOperationException(
                $"Cross-thread Win32 UI access violation: expected STA thread {UiThreadId}, current thread is {Environment.CurrentManagedThreadId}.");
        }
    }

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _queue.Enqueue(action);
        var hwnd = Volatile.Read(ref _messageHwnd);
        if (hwnd != 0 && OperatingSystem.IsWindows())
        {
            User32Interop.PostMessageW(hwnd, User32Interop.WmCailsDispatch, 0, 0);
        }
    }

    /// <inheritdoc />
    public async ValueTask InvokeAsync(Action action, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        _ = await InvokeAsync(() => { action(); return true; }, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask<T> InvokeAsync<T>(Func<T> func, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(func);
        if (ct.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<T>(ct);
        }

        if (CheckAccess())
        {
            return ValueTask.FromResult(func());
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            if (ct.IsCancellationRequested)
            {
                tcs.TrySetCanceled(ct);
                return;
            }

            try { tcs.TrySetResult(func()); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        });

        return new ValueTask<T>(tcs.Task);
    }

    /// <inheritdoc />
    public async ValueTask InvokeAsync(Func<CancellationToken, ValueTask> asyncAction, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(asyncAction);
        var inner = await InvokeAsync(() => asyncAction(ct), ct).ConfigureAwait(false);
        await inner.ConfigureAwait(false);
    }

    internal void DrainPending()
    {
        while (_queue.TryDequeue(out var action))
        {
            action();
        }
    }
}
