using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Xunit;

namespace Cails.Core.Tests.Dispatching;

public sealed class UiThreadAffinityTests
{
    [Fact]
    public async Task MockPlatformEnforcesStrictUiThreadAffinityAndMarshalsOntoUiThread()
    {
        await using var host = new MockPlatformHost(strictThreadCheck: true);
        var window = await host.Dispatcher.InvokeAsync(
            () => host.CreateWindow("w1", new WindowOptions("Initial")));

        Assert.False(host.Dispatcher.CheckAccess());
        Assert.Throws<InvalidOperationException>(() => window.SetTitle("Illegal Off-Thread Call"));

        var executedThreadId = await host.Dispatcher.InvokeAsync(() =>
        {
            window.SetTitle("Safe UI-Thread Call");
            return Environment.CurrentManagedThreadId;
        });

        Assert.Equal(host.Dispatcher.UiThreadId, executedThreadId);
        Assert.Equal("Safe UI-Thread Call", window.Title);
    }
}
