using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Core.Tests.Fixtures;
using Cails.Platform.Mock.Hosting;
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
}
