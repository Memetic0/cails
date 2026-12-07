using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Dispatching;
using Cails.Platform.MacOS.Interop;

namespace Cails.Platform.MacOS.Dispatching;

/// <summary>
/// macOS main-queue <see cref="IUiDispatcher"/> using Grand Central Dispatch (<c>dispatch_async_f</c>).
/// </summary>
public sealed class MacOSUiDispatcher : IUiDispatcher
{
    private int _uiThreadId;
    private int _isRunning;

    internal void BindCurrentThread()
    {
        Volatile.Write(ref _uiThreadId, Environment.CurrentManagedThreadId);
        Volatile.Write(ref _isRunning, 1);
    }

    internal void MarkStopped() => Volatile.Write(ref _isRunning, 0);

    internal bool IsRunning => UiThreadId != 0 && Volatile.Read(ref _isRunning) != 0;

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
                $"Cross-thread AppKit UI access violation: expected thread-0 {UiThreadId}, current thread is {Environment.CurrentManagedThreadId}.");
        }
    }

    /// <inheritdoc />
    public unsafe void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!OperatingSystem.IsMacOS()) { return; }
        var handle = GCHandle.Alloc(action);
        MacOSAppInterop.DispatchAsync(&OnDispatchCallback, GCHandle.ToIntPtr(handle));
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
        if (ct.IsCancellationRequested) { return ValueTask.FromCanceled<T>(ct); }
        if (CheckAccess()) { return ValueTask.FromResult(func()); }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            if (ct.IsCancellationRequested) { tcs.TrySetCanceled(ct); return; }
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
    private static void OnDispatchCallback(nint userData)
    {
        try
        {
            var handle = GCHandle.FromIntPtr(userData);
            try { if (handle.Target is Action action) { action(); } }
            finally { if (handle.IsAllocated) { handle.Free(); } }
        }
        catch { /* Never unwind managed exceptions across Objective-C/GCD frames. */ }
    }
}
