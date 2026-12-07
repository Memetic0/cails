using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.Linux.Interop;

namespace Cails.Platform.Linux.Dispatching;

/// <summary>
/// GTK main-loop <see cref="IUiDispatcher"/> marshaling cross-thread work via <c>g_idle_add_full</c>.
/// </summary>
public sealed class LinuxUiDispatcher : IUiDispatcher
{
    private int _uiThreadId;
    private int _loopStopped;

    internal void BindCurrentThread() => Volatile.Write(ref _uiThreadId, Environment.CurrentManagedThreadId);
    internal void MarkLoopStopped() => Volatile.Write(ref _loopStopped, 1);
    internal bool IsRunning => UiThreadId != 0 && Volatile.Read(ref _loopStopped) == 0;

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
                $"Cross-thread GTK access violation: expected UI thread {UiThreadId}, current thread is {Environment.CurrentManagedThreadId}.");
        }
    }

    /// <inheritdoc />
    public unsafe void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Volatile.Read(ref _loopStopped) != 0)
        {
            return;
        }

        var handle = GCHandle.Alloc(action);
        LinuxGtkInterop.PostIdle(&OnIdleCallback, &OnIdleDestroyed, GCHandle.ToIntPtr(handle));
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

        if (Volatile.Read(ref _loopStopped) != 0)
        {
            return ValueTask.FromException<T>(new ObjectDisposedException(nameof(LinuxUiDispatcher), "GTK main loop has exited."));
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

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnIdleCallback(nint userData)
    {
        try
        {
            var handle = GCHandle.FromIntPtr(userData);
            try
            {
                if (handle.Target is Action action) { action(); }
            }
            finally
            {
                handle.Free();
            }
        }
        catch { /* Never let managed exceptions unwind across C/GLib frames. */ }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnIdleDestroyed(nint userData)
    {
        try
        {
            var handle = GCHandle.FromIntPtr(userData);
            if (handle.IsAllocated) { handle.Free(); }
        }
        catch { /* Never let managed exceptions unwind across C/GLib frames. */ }
    }
}
