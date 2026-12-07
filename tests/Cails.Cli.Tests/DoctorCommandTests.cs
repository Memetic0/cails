using System.Runtime.InteropServices;
using System.Text.Json;
using Cails.Cli.Commands;
using Cails.Cli.Doctor;
using Cails.Cli.Doctor.Types;
using Cails.Cli.Manifest.Serialization;
using Cails.Cli.Parsing;
using Xunit;

namespace Cails.Cli.Tests;

public sealed class DoctorCommandTests
{
    [Fact]
    public async Task DoctorJsonReportsAccurateStructuredDiagnosticsOnLiveHost()
    {
        var app = new CliApplication();
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var rc = await app.RunAsync(["doctor", "--json"], stdout, stderr);
        Assert.Equal(0, rc);
        Assert.True(string.IsNullOrWhiteSpace(stderr.ToString()));

        var report = JsonSerializer.Deserialize(stdout.ToString(), CailsManifestJsonContext.Default.DoctorReportInfo);
        Assert.NotNull(report);
        Assert.True(report.Healthy);
        Assert.Contains(report.Checks, c => c.Id == "dotnet-sdk" && c.Status == DoctorCheckStatus.Ok);
        Assert.Contains(report.Checks, c => c.Id is "webkit2gtk" or "xcode-clt" or "webview2" && c.Status == DoctorCheckStatus.Ok);
    }

    [Theory]
    [InlineData("linux", "webkit2gtk", true)]
    [InlineData("macos", "xcode-clt", true)]
    [InlineData("windows", "webview2", true)]
    [InlineData("linux", "webkit2gtk", false)]
    [InlineData("macos", "xcode-clt", false)]
    [InlineData("windows", "webview2", false)]
    public async Task DoctorJsonCoversAllThreeOperatingSystemsHealthyAndUnhealthy(string osKey, string expectedNativeId, bool healthy)
    {
        var platform = osKey switch
        {
            "windows" => OSPlatform.Windows,
            "macos" => OSPlatform.OSX,
            _ => OSPlatform.Linux,
        };

        var runner = new FakeDoctorProbeRunner(platform, healthy);
        var doctorCmd = new DoctorCommand(new EnvironmentDoctor(runner));
        var app = new CliApplication([doctorCmd]);
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var rc = await app.RunAsync(["doctor", "--json"], stdout, stderr);
        Assert.Equal(healthy ? 0 : 1, rc);

        var report = JsonSerializer.Deserialize(stdout.ToString(), CailsManifestJsonContext.Default.DoctorReportInfo);
        Assert.NotNull(report);
        Assert.Equal(osKey, report.Os);
        Assert.Equal(healthy, report.Healthy);

        var nativeCheck = Assert.Single(report.Checks, c => c.Id == expectedNativeId);
        Assert.Equal(healthy ? DoctorCheckStatus.Ok : DoctorCheckStatus.Error, nativeCheck.Status);
        if (!healthy)
        {
            Assert.False(string.IsNullOrWhiteSpace(nativeCheck.InstallHint));
        }
    }

    private sealed class FakeDoctorProbeRunner(OSPlatform platform, bool healthy) : IDoctorProbeRunner
    {
        public OSPlatform Platform => platform;
        public string Architecture => "x64";

        public Task<ProbeOutputInfo> RunAsync(string fileName, string arguments, CancellationToken ct)
        {
            var result = fileName switch
            {
                "dotnet" => new ProbeOutputInfo(true, 0, "10.0.401", string.Empty),
                "node" => new ProbeOutputInfo(true, 0, "v24.22.3", string.Empty),
                "pnpm" => new ProbeOutputInfo(true, 0, "10.12.0", string.Empty),
                "bun" => new ProbeOutputInfo(true, 0, "1.4.5", string.Empty),
                "pkg-config" => healthy ? new ProbeOutputInfo(true, 0, "2.54.3", string.Empty) : new ProbeOutputInfo(true, 1, string.Empty, "not found"),
                "xcode-select" => healthy ? new ProbeOutputInfo(true, 0, "/Library/Developer/CommandLineTools", string.Empty) : new ProbeOutputInfo(true, 2, string.Empty, "missing"),
                "reg" => healthy ? new ProbeOutputInfo(true, 0, "    pv    REG_SZ    132.0.2957.115", string.Empty) : new ProbeOutputInfo(true, 1, string.Empty, "ERROR: The system was unable to find the specified registry key"),
                _ => new ProbeOutputInfo(false, -1, string.Empty, "not found"),
            };

            return Task.FromResult(result);
        }
    }
}
