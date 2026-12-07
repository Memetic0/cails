using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Core.Tests.Fixtures;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Hosting;

public sealed class CailsAppBuilderTests
{
    [Fact]
    public async Task AppBuilderResolvesSingletonAndScopedServicesAndHonorsAppSettingsOverrides()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"cails-cfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "appsettings.json"),
                """
                {
                  "Cails": {
                    "ApplicationId": "com.example.fromfile",
                    "ApplicationName": "ConfiguredApp",
                    "SingleInstance": true,
                    "QuitOnLastWindowClosed": false
                  },
                  "Custom": {
                    "Greeting": "Hello from appsettings"
                  }
                }
                """);

            var builder = CailsApp.CreateBuilder(
                args: ["--Cails:ApplicationName=CliOverrideApp"],
                basePath: tempDir);
            builder.UsePlatform(new MockPlatformHost());
            builder.Services.AddCailsService<SingletonDisposableTracker>(ServiceLifetime.Singleton);
            builder.Services.AddCailsService<ScopedInstanceTracker>(ServiceLifetime.Scoped);

            await using var app = builder.Build();

            Assert.Equal("com.example.fromfile", app.Options.ApplicationId);
            Assert.Equal("CliOverrideApp", app.Options.ApplicationName);
            Assert.True(app.Options.SingleInstance);
            Assert.False(app.Options.QuitOnLastWindowClosed);
            Assert.Equal("Hello from appsettings", app.Configuration["Custom:Greeting"]);

            var s1 = app.Services.GetRequiredService<SingletonDisposableTracker>();
            var s2 = app.Services.GetRequiredService<SingletonDisposableTracker>();
            Assert.Equal(s1.InstanceId, s2.InstanceId);

            Guid scoped1, scoped2;
            using (var scopeA = app.Services.CreateScope())
            {
                scoped1 = scopeA.ServiceProvider.GetRequiredService<ScopedInstanceTracker>().InstanceId;
            }

            using (var scopeB = app.Services.CreateScope())
            {
                scoped2 = scopeB.ServiceProvider.GetRequiredService<ScopedInstanceTracker>().InstanceId;
            }

            Assert.NotEqual(scoped1, scoped2);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task BuildAutoActivatesBridgeHostAndEnforcesGlobalEnableDevToolsSecurityOption()
    {
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge(configureSecurity: sec => sec.EnableDevTools = false);

        await using var app = builder.Build();
        // Deliberately do NOT manually resolve IBridgeHost — Build() must auto-activate it!
        var registry = app.Services.GetRequiredService<IServiceInvokerRegistry>();
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("Ping", "Echo", (req, _) => ValueTask.FromResult(req)));

        // Request EnableDevTools = true on the window; CailsSecurityOptions.EnableDevTools = false must override it!
        var win = (MockWindowHandle)await app.Windows.CreateMainAsync(
            new WindowOptions("DevToolsCheck", InitialUri: new Uri("cails://app/"), EnableDevTools: true));
        Assert.False(win.WebView.IsDevToolsEnabled);

        // Verify navigation policy and RPC bridge are actively wired on the window.
        await app.Dispatcher.InvokeAsync(() => win.MockWebView.Navigate(new Uri("https://evil.example/")));
        Assert.Equal(new Uri("cails://app/"), win.MockWebView.CurrentUri);

        var w = new ProtoWriter(8);
        w.WriteStringField(1, "auto-wired");
        await win.MockWebView.SimulateJsMessageAsync(
            GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("c:1", "/Ping/Echo", w.ToArray())),
            new Uri("cails://app/"));

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
        while (win.MockWebView.SentMessagesToJs.Count == 0 && DateTimeOffset.UtcNow < deadline) { await Task.Delay(5); }
        Assert.NotEmpty(win.MockWebView.SentMessagesToJs);
        var reply = GrpcEnvelopeCodec.Deserialize(win.MockWebView.SentMessagesToJs[0]);
        Assert.Equal(GrpcWireKind.UnaryReply, reply.Kind);
    }
}
