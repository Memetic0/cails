using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Cails.Cli.Doctor.Types;

namespace Cails.Cli.Doctor;

/// <summary>
/// Probes local .NET 10 SDK, JavaScript runtimes/package managers, and OS-native WebView toolchains.
/// </summary>
public sealed partial class EnvironmentDoctor
{
    private readonly IDoctorProbeRunner _runner;

    /// <summary>Initializes a new instance of the <see cref="EnvironmentDoctor"/> class.</summary>
    public EnvironmentDoctor(IDoctorProbeRunner? runner = null)
    {
        _runner = runner ?? new SystemDoctorProbeRunner();
    }

    [GeneratedRegex(@"(\d+)\.(\d+)(?:\.(\d+))?", RegexOptions.CultureInvariant)]
    private static partial Regex SemVerRegex();

    /// <summary>Runs all environment checks and produces a structured <see cref="DoctorReportInfo"/>.</summary>
    public async Task<DoctorReportInfo> RunAsync(CancellationToken ct = default)
    {
        var checks = new List<DoctorCheckInfo>
        {
            await ProbeDotNetAsync(ct).ConfigureAwait(false),
            await ProbeNodeAsync(ct).ConfigureAwait(false),
            await ProbeOptionalToolAsync("pnpm", "pnpm", "pnpm", "--version", "npm install -g pnpm", ct).ConfigureAwait(false),
            await ProbeOptionalToolAsync("bun", "Bun", "bun", "--version", "https://bun.sh/", ct).ConfigureAwait(false),
            await ProbePlatformNativeAsync(ct).ConfigureAwait(false),
        };

        var osName = _runner.Platform == OSPlatform.Windows ? "windows"
            : _runner.Platform == OSPlatform.OSX ? "macos"
            : "linux";

        var healthy = checks.All(c => !c.Required || c.Status != DoctorCheckStatus.Error);
        return new DoctorReportInfo(osName, _runner.Architecture, healthy, checks);
    }

    private async Task<DoctorCheckInfo> ProbeDotNetAsync(CancellationToken ct)
    {
        var res = await _runner.RunAsync("dotnet", "--version", ct).ConfigureAwait(false);
        if (!res.Found || res.ExitCode != 0)
        {
            return new DoctorCheckInfo(
                "dotnet-sdk", ".NET 10 SDK", DoctorCheckStatus.Error, true, null,
                ".NET SDK was not found on PATH.", "Install .NET 10 SDK from https://dot.net/download");
        }

        var ver = FirstLine(res.StandardOutput);
        var major = ParseMajor(ver);
        return major >= 10
            ? new DoctorCheckInfo("dotnet-sdk", ".NET 10 SDK", DoctorCheckStatus.Ok, true, ver, $".NET SDK {ver} detected.")
            : new DoctorCheckInfo(
                "dotnet-sdk", ".NET 10 SDK", DoctorCheckStatus.Error, true, ver,
                $"Detected .NET SDK {ver}, but Cails requires .NET 10.0 or newer.",
                "Upgrade to .NET 10 SDK from https://dot.net/download");
    }

    private async Task<DoctorCheckInfo> ProbeNodeAsync(CancellationToken ct)
    {
        var res = await _runner.RunAsync("node", "--version", ct).ConfigureAwait(false);
        if (!res.Found || res.ExitCode != 0)
        {
            return new DoctorCheckInfo(
                "node", "Node.js", DoctorCheckStatus.Warn, false, null,
                "Node.js was not found on PATH.", "Install Node.js 22+ from https://nodejs.org/");
        }

        var ver = FirstLine(res.StandardOutput).TrimStart('v', 'V');
        var major = ParseMajor(ver);
        return major >= 22
            ? new DoctorCheckInfo("node", "Node.js", DoctorCheckStatus.Ok, false, ver, $"Node.js {ver} detected.")
            : new DoctorCheckInfo(
                "node", "Node.js", DoctorCheckStatus.Warn, false, ver,
                $"Node.js {ver} detected; Vite 8 and Angular 22 require Node.js 22+.",
                "Upgrade to Node.js 22+ or 24 LTS from https://nodejs.org/");
    }

    private async Task<DoctorCheckInfo> ProbeOptionalToolAsync(
        string id, string name, string exe, string args, string hint, CancellationToken ct)
    {
        var res = await _runner.RunAsync(exe, args, ct).ConfigureAwait(false);
        if (!res.Found || res.ExitCode != 0)
        {
            return new DoctorCheckInfo(id, name, DoctorCheckStatus.Warn, false, null, $"{name} is not installed (optional).", hint);
        }

        var ver = FirstLine(res.StandardOutput);
        return new DoctorCheckInfo(id, name, DoctorCheckStatus.Ok, false, ver, $"{name} {ver} detected.");
    }

    private Task<DoctorCheckInfo> ProbePlatformNativeAsync(CancellationToken ct)
    {
        if (_runner.Platform == OSPlatform.Windows) { return ProbeWebView2Async(ct); }
        if (_runner.Platform == OSPlatform.OSX) { return ProbeXcodeCltAsync(ct); }
        return ProbeLinuxWebKitAsync(ct);
    }

    private async Task<DoctorCheckInfo> ProbeLinuxWebKitAsync(CancellationToken ct)
    {
        var res = await _runner.RunAsync("pkg-config", "--modversion webkit2gtk-4.1", ct).ConfigureAwait(false);
        if (res.Found && res.ExitCode == 0 && !string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            var ver = FirstLine(res.StandardOutput);
            return new DoctorCheckInfo(
                "webkit2gtk", "WebKit2GTK 4.1 (Linux)", DoctorCheckStatus.Ok, true, ver,
                $"webkit2gtk-4.1 {ver} available via pkg-config.");
        }

        return new DoctorCheckInfo(
            "webkit2gtk", "WebKit2GTK 4.1 (Linux)", DoctorCheckStatus.Error, true, null,
            "pkg-config could not locate webkit2gtk-4.1.",
            "Install WebKit2GTK dev packages: sudo apt-get install -y libwebkit2gtk-4.1-dev (or dnf install webkit2gtk4.1-devel)");
    }

    private async Task<DoctorCheckInfo> ProbeXcodeCltAsync(CancellationToken ct)
    {
        var res = await _runner.RunAsync("xcode-select", "-p", ct).ConfigureAwait(false);
        if (res.Found && res.ExitCode == 0 && !string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            var path = FirstLine(res.StandardOutput);
            return new DoctorCheckInfo(
                "xcode-clt", "Xcode Command Line Tools (macOS)", DoctorCheckStatus.Ok, true, path,
                $"Xcode CLT detected at {path}.");
        }

        return new DoctorCheckInfo(
            "xcode-clt", "Xcode Command Line Tools (macOS)", DoctorCheckStatus.Error, true, null,
            "Xcode Command Line Tools are not installed.",
            "Run: xcode-select --install");
    }

    private async Task<DoctorCheckInfo> ProbeWebView2Async(CancellationToken ct)
    {
        const string regArgs = @"query ""HKLM\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"" /v pv";
        var res = await _runner.RunAsync("reg", regArgs, ct).ConfigureAwait(false);
        if (!res.Found || res.ExitCode != 0)
        {
            const string hkcuArgs = @"query ""HKCU\Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"" /v pv";
            res = await _runner.RunAsync("reg", hkcuArgs, ct).ConfigureAwait(false);
        }

        if (res.Found && res.ExitCode == 0 && !string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            var match = SemVerRegex().Match(res.StandardOutput);
            var ver = match.Success ? match.Value : "installed";
            return new DoctorCheckInfo(
                "webview2", "Microsoft Edge WebView2 Runtime (Windows)", DoctorCheckStatus.Ok, true, ver,
                $"WebView2 Evergreen Runtime {ver} detected.");
        }

        return new DoctorCheckInfo(
            "webview2", "Microsoft Edge WebView2 Runtime (Windows)", DoctorCheckStatus.Error, true, null,
            "Microsoft Edge WebView2 Runtime was not detected in the Windows registry.",
            "Run: winget install Microsoft.EdgeWebView2Runtime");
    }

    private static string FirstLine(string text)
    {
        var idx = text.IndexOfAny(['\r', '\n']);
        return (idx >= 0 ? text[..idx] : text).Trim();
    }

    private static int ParseMajor(string versionText)
    {
        var match = SemVerRegex().Match(versionText);
        return match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var major)
            ? major
            : 0;
    }
}
