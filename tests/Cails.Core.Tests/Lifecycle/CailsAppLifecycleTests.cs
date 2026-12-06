using Cails.Core.Hosting;
using Cails.Core.Lifecycle.Types;
using Cails.Core.Tests.Fixtures;
using Cails.Platform.Mock.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Lifecycle;

public sealed class CailsAppLifecycleTests
{
    [Fact]
    public async Task AppLifecycleTransitionsDeterministicallyAndDisposesAsyncServices()
    {
        var transitions = new List<CailsAppState>();
        var hookOrder = new List<string>();

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddSingleton<SingletonDisposableTracker>();

        var app = builder.Build();
        var tracker = app.Services.GetRequiredService<SingletonDisposableTracker>();
        Assert.Equal(CailsAppState.Initialized, app.State);

        app.StateChanged += (_, state) => { lock (transitions) { transitions.Add(state); } };
        app.OnStartup(_ => { hookOrder.Add("startup"); return ValueTask.CompletedTask; });
        app.OnReady(_ => { hookOrder.Add("ready"); app.Quit(0); return ValueTask.CompletedTask; });
        app.OnShutdown(_ =>
        {
            hookOrder.Add("shutdown");
            Assert.False(tracker.DisposedAsync);
            return ValueTask.CompletedTask;
        });

        var exitCode = await app.RunAsync();

        Assert.Equal(0, exitCode);
        Assert.Equal(CailsAppState.Disposed, app.State);
        Assert.True(tracker.DisposedAsync);
        Assert.Equal(["startup", "ready", "shutdown"], hookOrder);
        Assert.Equal(
            [CailsAppState.Ready, CailsAppState.Running, CailsAppState.Stopping, CailsAppState.Disposed],
            transitions);
    }
}
