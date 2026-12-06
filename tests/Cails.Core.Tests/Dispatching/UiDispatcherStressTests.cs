using System.Diagnostics;
using Cails.Platform.Mock.Hosting;
using Xunit;

namespace Cails.Core.Tests.Dispatching;

public sealed class UiDispatcherStressTests
{
    [Fact]
    public async Task DispatcherHandles1000ConcurrentCallsReentrantInvokeAndCancellationUnder500ms()
    {
        await using var host = new MockPlatformHost(strictThreadCheck: true);
        var dispatcher = host.Dispatcher;

        var sw = Stopwatch.StartNew();
        var completedCount = 0;

        var tasks = new Task[1000];
        for (var i = 0; i < tasks.Length; i++)
        {
            var idx = i;
            tasks[i] = Task.Run(async () =>
            {
                if (idx % 10 == 0)
                {
                    var nestedResult = await dispatcher.InvokeAsync(() =>
                        dispatcher.InvokeAsync(() => idx * 2).AsTask().GetAwaiter().GetResult());
                    Assert.Equal(idx * 2, nestedResult);
                }
                else
                {
                    var tid = await dispatcher.InvokeAsync(() => Environment.CurrentManagedThreadId);
                    Assert.Equal(dispatcher.UiThreadId, tid);
                }

                Interlocked.Increment(ref completedCount);
            });
        }

        using var cancelledCts = new CancellationTokenSource();
        await cancelledCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => dispatcher.InvokeAsync(() => 42, cancelledCts.Token).AsTask());

        await Task.WhenAll(tasks);
        sw.Stop();

        Assert.Equal(1000, completedCount);
        Assert.True(
            sw.ElapsedMilliseconds < 500,
            $"1,000 concurrent cross-thread InvokeAsync calls took {sw.ElapsedMilliseconds} ms (budget: < 500 ms).");
    }
}
