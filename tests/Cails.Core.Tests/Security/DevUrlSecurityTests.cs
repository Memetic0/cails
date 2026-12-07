using Cails.Assets.Pipeline.Types;
using Cails.Assets.Providers;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Core.Security;
using Cails.Core.Security.Types;
using Cails.Platform.Mock.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Security;

[Collection("DevUrlEnvironment")]
public sealed class DevUrlSecurityTests
{
    [Fact]
    public async Task ReleaseDefaultDeniesEnvAndCliDevUrlOverrides()
    {
        var previous = Environment.GetEnvironmentVariable("CAILS_DEV_URL");
        var previousAllow = Environment.GetEnvironmentVariable("CAILS_ALLOW_DEV_URL");
        try
        {
            Environment.SetEnvironmentVariable("CAILS_DEV_URL", "http://127.0.0.1:5173");
            Environment.SetEnvironmentVariable("CAILS_ALLOW_DEV_URL", "true");

            var builder = CailsApp.CreateBuilder(["--DEV_URL=https://evil.example:8443", "--DEV_BOUNDS_FILE=/tmp/bounds.json"]);
            builder.Options.AllowDevServerOverride = false;
            builder.UsePlatform(new MockPlatformHost());
            builder.Services.AddCailsBridge(new InMemoryAssetProvider([]));

            await using var app = builder.Build();
            var security = app.Services.GetRequiredService<CailsSecurityOptions>();
            var assets = app.Services.GetRequiredService<AssetPipelineOptions>();

            Assert.Null(app.Options.DevServerUri);
            Assert.Null(app.Options.DevWindowBoundsFile);
            Assert.False(security.IsDevelopment);
            Assert.False(security.EnableDevTools);
            Assert.False(security.IncludeExceptionDetails);
            Assert.DoesNotContain("http://127.0.0.1:5173", security.AllowedMessageOrigins);
            Assert.DoesNotContain("https://evil.example:8443", security.AllowedMessageOrigins);
            Assert.Equal(AssetPipelineOptions.DefaultProductionCsp, assets.GetEffectiveContentSecurityPolicy());
        }
        finally
        {
            Environment.SetEnvironmentVariable("CAILS_DEV_URL", previous);
            Environment.SetEnvironmentVariable("CAILS_ALLOW_DEV_URL", previousAllow);
        }
    }

    [Theory]
    [InlineData("https://evil.example:5173")]
    [InlineData("http://192.168.1.10:5173")]
    [InlineData("file:///etc/passwd")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://user:pass@localhost:5173")]
    public async Task NonLoopbackOrUnsafeDevUrlsAreRejectedEvenWhenOverridesEnabled(string candidate)
    {
        var previous = Environment.GetEnvironmentVariable("CAILS_DEV_URL");
        try
        {
            Environment.SetEnvironmentVariable("CAILS_DEV_URL", candidate);

            var builder = CailsApp.CreateBuilder([$"--DEV_URL={candidate}"]);
            builder.Options.AllowDevServerOverride = true;
            builder.UsePlatform(new MockPlatformHost());
            builder.Services.AddCailsBridge(new InMemoryAssetProvider([]));

            await using var app = builder.Build();
            var security = app.Services.GetRequiredService<CailsSecurityOptions>();

            Assert.Null(app.Options.DevServerUri);
            Assert.False(security.IsDevelopment);
            Assert.False(security.EnableDevTools);
            Assert.False(security.IncludeExceptionDetails);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CAILS_DEV_URL", previous);
        }
    }

    [Fact]
    public async Task LoopbackDevUrlAppliesDevelopmentOverridesAndNormalizesDefaultPorts()
    {
        var previous = Environment.GetEnvironmentVariable("CAILS_DEV_URL");
        try
        {
            Environment.SetEnvironmentVariable("CAILS_DEV_URL", "http://localhost:5173");

            var builder = CailsApp.CreateBuilder();
            builder.Options.AllowDevServerOverride = true;
            builder.UsePlatform(new MockPlatformHost());
            builder.Services.AddCailsBridge(new InMemoryAssetProvider([]));

            await using var app = builder.Build();
            var security = app.Services.GetRequiredService<CailsSecurityOptions>();
            var assets = app.Services.GetRequiredService<AssetPipelineOptions>();

            Assert.Equal(new Uri("http://localhost:5173"), app.Options.DevServerUri);
            Assert.True(security.IsDevelopment);
            Assert.True(security.EnableDevTools);
            Assert.True(security.IncludeExceptionDetails);
            Assert.Contains("http://localhost:5173", security.AllowedMessageOrigins);
            Assert.Contains("http://127.0.0.1:5173", security.AllowedMessageOrigins);
            Assert.Contains("http://localhost:5173", security.AllowedNavigationOrigins);
            Assert.Contains("http://127.0.0.1:5173", security.AllowedNavigationOrigins);
            Assert.Equal(AssetPipelineOptions.DefaultDevelopmentCsp, assets.GetEffectiveContentSecurityPolicy());

            // Default port normalization check: http://localhost -> http://127.0.0.1 (no :80)
            var defaultPortSecurity = new CailsSecurityOptions();
            DevOverridePolicy.ApplySecurityOverrides(defaultPortSecurity, new Uri("http://localhost"));
            Assert.Contains("http://localhost", defaultPortSecurity.AllowedMessageOrigins);
            Assert.Contains("http://127.0.0.1", defaultPortSecurity.AllowedMessageOrigins);
            Assert.DoesNotContain("http://127.0.0.1:80", defaultPortSecurity.AllowedMessageOrigins);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CAILS_DEV_URL", previous);
        }
    }
}
