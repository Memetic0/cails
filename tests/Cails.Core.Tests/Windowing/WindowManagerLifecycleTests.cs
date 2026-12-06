using Cails.Core.Hosting;
using Cails.Core.Lifecycle.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Xunit;

namespace Cails.Core.Tests.Windowing;

public sealed class WindowManagerLifecycleTests
{
    [Fact]
    public async Task WindowManagerOpensFiveWindowsClosesFourStaysAliveThenClosesLastToExit()
    {
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        var app = builder.Build();

        var readyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.OnReady(_ => { readyTcs.TrySetResult(); return ValueTask.CompletedTask; });

        var runTask = app.RunAsync();
        await readyTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var windows = new List<IWindowHandle>();
        for (var i = 0; i < 5; i++)
        {
            var win = i == 0
                ? await app.Windows.CreateMainAsync(new WindowOptions($"Win {i + 1}"))
                : await app.Windows.CreateAsync(new WindowOptions($"Win {i + 1}"));
            windows.Add(win);
        }

        Assert.Equal(5, app.Windows.Count);
        Assert.Equal(["w1", "w2", "w3", "w4", "w5"], windows.Select(w => w.Id).ToArray());

        for (var i = 0; i < 4; i++)
        {
            await app.Windows.CloseAsync(windows[i].Id);
        }

        Assert.Equal(1, app.Windows.Count);
        Assert.False(runTask.IsCompleted);
        Assert.Equal(CailsAppState.Running, app.State);

        await app.Windows.CloseAsync(windows[4].Id);
        var exitCode = await runTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, exitCode);
        Assert.Equal(0, app.Windows.Count);
        Assert.Equal(CailsAppState.Disposed, app.State);
    }

    [Fact]
    public async Task WindowManagerKeepAlivePreventsShutdownWhenLastWindowCloses()
    {
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        var app = builder.Build();
        app.Windows.KeepAlive = true;

        var readyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.OnReady(_ => { readyTcs.TrySetResult(); return ValueTask.CompletedTask; });

        var runTask = app.RunAsync();
        await readyTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var w1 = await app.Windows.CreateMainAsync(new WindowOptions("TrayBacked"));
        await app.Windows.CloseAsync(w1.Id);
        await Task.Delay(50);

        Assert.Equal(0, app.Windows.Count);
        Assert.False(runTask.IsCompleted);

        app.Quit(0);
        Assert.Equal(0, await runTask.WaitAsync(TimeSpan.FromSeconds(5)));
    }
}
