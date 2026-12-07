using Cails.Core.Hosting;
using Cails.Core.Lifecycle.Types;
using Cails.Platform.Mock.Hosting;
using Xunit;

namespace Cails.Core.Tests.Lifecycle;

public sealed class CailsAppReadyFaultShutdownTests
{
    [Fact]
    public async Task ReadyHookExceptionTriggersCleanShutdownAndReturnsExitCodeOne()
    {
        var shutdownRan = false;
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        await using var app = builder.Build();

        app.OnReady(_ => throw new InvalidOperationException("Simulated startup failure inside OnReady."));
        app.OnShutdown(_ =>
        {
            shutdownRan = true;
            return ValueTask.CompletedTask;
        });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var exitCode = await app.RunAsync(cts.Token);

        Assert.Equal(1, exitCode);
        Assert.True(shutdownRan);
        Assert.Equal(CailsAppState.Disposed, app.State);
    }
}
