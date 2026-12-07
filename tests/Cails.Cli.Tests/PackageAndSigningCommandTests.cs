using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using Cails.Cli.Packaging;
using Cails.Cli.Packaging.Types;
using Cails.Cli.Parsing;
using Cails.Cli.Tests.Helpers;
using Xunit;

namespace Cails.Cli.Tests;

public sealed class PackageAndSigningCommandTests
{
    [Fact]
    public async Task WindowsNsisAndPortablePackagingGeneratesPerMonitorV2ManifestAndInstallerScript()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-pkg-win");
        try
        {
            var (app, binPath) = await ScaffoldFakeProjectWithBinaryAsync(tempRoot, "WinDemo");
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var rc = await app.RunAsync(
                ["package", "--project", tempRoot, "--format", "nsis", "--version", "1.2.3", "--binary", binPath],
                stdout, stderr);

            Assert.True(rc == 0, $"package nsis failed:\n{stdout}\n{stderr}");
            var pkgDir = Path.Combine(tempRoot, "build", "packages");
            var manifestPath = Path.Combine(pkgDir, "win-demo-win-x64", "WinDemo.exe.manifest");
            var nsiPath = Path.Combine(pkgDir, "win-demo-1.2.3-setup.nsi");

            Assert.True(File.Exists(manifestPath));
            Assert.True(File.Exists(nsiPath));

            var manifest = File.ReadAllText(manifestPath);
            Assert.Contains("PerMonitorV2", manifest, StringComparison.Ordinal);
            Assert.Contains("1.2.3.0", manifest, StringComparison.Ordinal);

            var nsi = File.ReadAllText(nsiPath);
            Assert.Contains("MUI2.nsh", nsi, StringComparison.Ordinal);
            Assert.Contains("WinDemo.exe", nsi, StringComparison.Ordinal);
            Assert.Contains("Uninstall.exe", nsi, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }

    [Fact]
    public async Task MacAppBundlePackagingCreatesInfoPlistPkgInfoEntitlementsAndExecutable()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-pkg-mac");
        try
        {
            var (app, binPath) = await ScaffoldFakeProjectWithBinaryAsync(tempRoot, "MacDemo");
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            var rc = await app.RunAsync(
                ["package", "--project", tempRoot, "--format", "dmg", "--version", "2.0.1", "--binary", binPath],
                stdout, stderr);

            Assert.True(rc == 0, $"package dmg failed:\n{stdout}\n{stderr}");
            var pkgDir = Path.Combine(tempRoot, "build", "packages");
            var bundleRoot = Path.Combine(pkgDir, "MacDemo.app", "Contents");
            Assert.True(File.Exists(Path.Combine(bundleRoot, "Info.plist")));
            Assert.True(File.Exists(Path.Combine(bundleRoot, "PkgInfo")));
            Assert.False(File.Exists(Path.Combine(bundleRoot, "entitlements.plist")));
            Assert.True(File.Exists(Path.Combine(pkgDir, "MacDemo.entitlements.plist")));
            Assert.True(File.Exists(Path.Combine(bundleRoot, "MacOS", "MacDemo")));
            var icnsPath = Path.Combine(bundleRoot, "Resources", "AppIcon.icns");
            Assert.True(File.Exists(icnsPath));
            Assert.True(new FileInfo(icnsPath).Length > 8);

            var plist = File.ReadAllText(Path.Combine(bundleRoot, "Info.plist"));
            Assert.Contains("com.cails.mac_demo", plist, StringComparison.Ordinal);
            Assert.Contains("2.0.1", plist, StringComparison.Ordinal);
            Assert.Contains("NSHighResolutionCapable", plist, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }

    [Fact]
    public async Task LinuxDebAndAppDirPackagingProducesValidArDebArchiveAndExecutableAppRun()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-pkg-linux");
        try
        {
            var (app, binPath) = await ScaffoldFakeProjectWithBinaryAsync(tempRoot, "LinuxDemo");
            var stdout = new StringWriter();
            var stderr = new StringWriter();

            // Build .deb
            var debRc = await app.RunAsync(
                ["package", "--project", tempRoot, "--format", "deb", "--version", "0.9.0", "--arch", "x64", "--binary", binPath],
                stdout, stderr);
            Assert.True(debRc == 0, $"package deb failed:\n{stdout}\n{stderr}");

            var debPath = Path.Combine(tempRoot, "build", "packages", "linux-demo_0.9.0_amd64.deb");
            Assert.True(File.Exists(debPath), $"Expected .deb at '{debPath}'.");

            // Verify Unix `ar` archive structure with system /usr/bin/ar when on Linux
            if (OperatingSystem.IsLinux() && File.Exists("/usr/bin/ar"))
            {
                var (arRc, arOut, arErr) = await CliTestHarness.RunProcessAsync("/usr/bin/ar", $"t \"{debPath}\"", tempRoot);
                Assert.True(arRc == 0, $"ar t failed:\n{arOut}\n{arErr}");
                var members = arOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                Assert.Equal(["debian-binary", "control.tar.gz", "data.tar.gz"], members);

                // Extract data.tar.gz and verify contents + execute ./usr/bin/linux-demo
                var extractDir = Path.Combine(tempRoot, "deb-extract");
                Directory.CreateDirectory(extractDir);
                var (arX, _, arXErr) = await CliTestHarness.RunProcessAsync("/usr/bin/ar", $"x \"{debPath}\"", extractDir);
                Assert.True(arX == 0, $"ar x failed: {arXErr}");

                var controlText = ReadSingleTarGzEntry(Path.Combine(extractDir, "control.tar.gz"), "./control");
                Assert.Contains("Package: linux-demo", controlText, StringComparison.Ordinal);
                Assert.Contains("Version: 0.9.0", controlText, StringComparison.Ordinal);
                Assert.Contains("libwebkit2gtk-4.1-0", controlText, StringComparison.Ordinal);

                var dataEntries = ListTarGzEntries(Path.Combine(extractDir, "data.tar.gz"));
                Assert.Contains("./usr/bin/linux-demo", dataEntries);
                Assert.Contains("./usr/share/applications/linux-demo.desktop", dataEntries);
                Assert.Contains("./usr/share/icons/hicolor/scalable/apps/linux-demo.svg", dataEntries);
            }

            // Build AppDir / AppImage layout and execute AppRun
            var appImgRc = await app.RunAsync(
                ["package", "--project", tempRoot, "--format", "appimage", "--version", "0.9.0", "--binary", binPath],
                stdout, stderr);
            Assert.True(appImgRc == 0, $"package appimage failed:\n{stdout}\n{stderr}");

            var appRun = Path.Combine(tempRoot, "build", "packages", "LinuxDemo.AppDir", "AppRun");
            Assert.True(File.Exists(appRun));
            if (OperatingSystem.IsLinux())
            {
                var (runRc, runOut, runErr) = await CliTestHarness.RunProcessAsync(appRun, string.Empty, tempRoot);
                Assert.True(runRc == 0, $"AppRun failed:\n{runOut}\n{runErr}");
                Assert.Contains("CAILS_PACKAGED_BINARY_OK", runOut, StringComparison.Ordinal);
            }
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }

    [Fact]
    public async Task SigningHookRunnerDryRunBuildsPlatformCommandsAndRedactsAllSecrets()
    {
        const string winSecret = "SuperSecretWinCertPass_9988!";
        const string appleSecret = "app-specific-notary-secret-xyz!";

        var winEnv = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["CAILS_SIGN_DRY_RUN"] = "1",
            ["CAILS_WINDOWS_SIGN_CERT"] = "/certs/release.pfx",
            ["CAILS_WINDOWS_SIGN_PASSWORD"] = winSecret,
        };

        var winResult = await SigningHookRunner.ExecuteAsync("/tmp/MyApp-setup.exe", PackageFormat.WindowsNsis, winEnv);
        Assert.True(winResult.Succeeded);
        Assert.Single(winResult.RedactedCommands);
        Assert.Contains("signtool sign", winResult.RedactedCommands[0], StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", winResult.RedactedCommands[0], StringComparison.Ordinal);
        Assert.DoesNotContain(winSecret, winResult.RedactedCommands[0], StringComparison.Ordinal);
        Assert.DoesNotContain(winSecret, winResult.RedactedOutput, StringComparison.Ordinal);

        var macEnv = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["CAILS_SIGN_DRY_RUN"] = "1",
            ["CAILS_MACOS_SIGN_IDENTITY"] = "Developer ID Application: Cails Labs (TEAM123)",
            ["CAILS_NOTARY_APPLE_ID"] = "release@cails.e2e.one",
            ["CAILS_NOTARY_PASSWORD"] = appleSecret,
            ["CAILS_NOTARY_TEAM_ID"] = "TEAM123",
        };

        var macResult = await SigningHookRunner.ExecuteAsync("/tmp/MyApp.dmg", PackageFormat.MacDmg, macEnv);
        Assert.True(macResult.Succeeded);
        Assert.Equal(2, macResult.RedactedCommands.Count);
        Assert.Contains("codesign --force", macResult.RedactedCommands[0], StringComparison.Ordinal);
        Assert.Contains("xcrun notarytool submit", macResult.RedactedCommands[1], StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", macResult.RedactedCommands[1], StringComparison.Ordinal);
        Assert.DoesNotContain(appleSecret, macResult.RedactedCommands[1], StringComparison.Ordinal);
        Assert.DoesNotContain(appleSecret, macResult.RedactedOutput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SigningHookRunnerEnforcesHttpsTimestampDefaultRejectsHttpAndSupportsBase64Certificate()
    {
        var base64Env = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["CAILS_SIGN_DRY_RUN"] = "1",
            ["CAILS_WINDOWS_SIGN_CERT_BASE64"] = "U0VDUkVUX1BGWF9CQVNFNjQ=",
            ["CAILS_WINDOWS_SIGN_PASSWORD"] = "TopSecretWinPass!",
        };

        var okSign = await SigningHookRunner.ExecuteAsync("/tmp/App.exe", PackageFormat.WindowsPortable, base64Env);
        Assert.True(okSign.Succeeded);
        Assert.Single(okSign.RedactedCommands);
        Assert.Contains("https://timestamp.digicert.com", okSign.RedactedCommands[0], StringComparison.Ordinal);
        Assert.DoesNotContain("/p ", okSign.RedactedCommands[0], StringComparison.Ordinal);
        Assert.DoesNotContain("TopSecretWinPass!", okSign.RedactedCommands[0], StringComparison.Ordinal);

        var httpEnv = new Dictionary<string, string?>(base64Env, StringComparer.OrdinalIgnoreCase)
        {
            ["CAILS_WINDOWS_TIMESTAMP_URL"] = "http://timestamp.digicert.com",
        };
        var badTs = await SigningHookRunner.ExecuteAsync("/tmp/App.exe", PackageFormat.WindowsPortable, httpEnv);
        Assert.False(badTs.Succeeded);
        Assert.Equal(2, badTs.ExitCode);
    }

    [Fact]
    public async Task WindowsMsixPackagingStagesAppxManifestRejectsUnknownFormatAndReportsFailingPackagerTools()
    {
        var tempRoot = CliTestHarness.CreateTempDir("cails-pkg-msix");
        try
        {
            var (app, binPath) = await ScaffoldFakeProjectWithBinaryAsync(tempRoot, "MsixDemo");

            // Unknown format returns clean exit code 2 (not an unhandled exception).
            var badErr = new StringWriter();
            var badRc = await app.RunAsync(["package", "--project", tempRoot, "--format", "bogus", "--binary", binPath], new StringWriter(), badErr);
            Assert.Equal(2, badRc);
            Assert.Contains("Unknown package format", badErr.ToString(), StringComparison.Ordinal);

            // MSIX format stages AppxManifest.xml + Assets/*.png and returns 0.
            var msixOut = new StringWriter();
            var msixErr = new StringWriter();
            var msixRc = await app.RunAsync(["package", "--project", tempRoot, "--format", "msix", "--version", "1.4.2", "--binary", binPath], msixOut, msixErr);
            Assert.True(msixRc == 0, $"package msix failed:\n{msixOut}\n{msixErr}");

            var msixDir = Path.Combine(tempRoot, "build", "packages", "msix-demo-msix-x64");
            var manifestPath = Path.Combine(msixDir, "AppxManifest.xml");
            Assert.True(File.Exists(manifestPath));
            Assert.True(File.Exists(Path.Combine(msixDir, "Assets", "StoreLogo.png")));
            var manifestXml = File.ReadAllText(manifestPath);
            Assert.Contains("Version=\"1.4.2.0\"", manifestXml, StringComparison.Ordinal);
            Assert.Contains("com.cails.msix_demo", manifestXml, StringComparison.Ordinal);

            // PackagingToolRunner distinguishes installed failing tool from missing tool.
            var failResult = PackagingToolRunner.Run(
                OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh",
                OperatingSystem.IsWindows() ? ["/d", "/s", "/c", "exit 7"] : ["-c", "echo boom >&2; exit 7"],
                tempRoot,
                TimeSpan.FromSeconds(10));
            Assert.True(failResult.ToolFound);
            Assert.Equal(7, failResult.ExitCode);
            Assert.Contains("boom", failResult.StdErr, StringComparison.Ordinal);
        }
        finally
        {
            CliTestHarness.DeleteDirBestEffort(tempRoot);
        }
    }

    private static async Task<(CliApplication App, string FakeBinaryPath)> ScaffoldFakeProjectWithBinaryAsync(string root, string projectName)
    {
        var app = new CliApplication();
        var initRc = await app.RunAsync(
            ["init", projectName, "-t", "vanilla-ts", "--pm", "bun", "-o", root, "--cails-root", CliTestHarness.FindRepoRoot()],
            new StringWriter(), new StringWriter());
        Assert.Equal(0, initRc);

        var binDir = Path.Combine(root, "build", "bin");
        Directory.CreateDirectory(binDir);
        var binPath = Path.Combine(binDir, projectName);
        File.WriteAllText(binPath, "#!/bin/sh\necho CAILS_PACKAGED_BINARY_OK\n", new UTF8Encoding(false));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                binPath,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        return (app, binPath);
    }

    private static string ReadSingleTarGzEntry(string tarGzPath, string expectedEntryName)
    {
        using var fs = File.OpenRead(tarGzPath);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var reader = new TarReader(gz);
        while (reader.GetNextEntry() is { } entry)
        {
            if (string.Equals(entry.Name, expectedEntryName, StringComparison.Ordinal) && entry.DataStream is not null)
            {
                using var sr = new StreamReader(entry.DataStream, Encoding.UTF8);
                return sr.ReadToEnd();
            }
        }

        throw new FileNotFoundException($"Entry '{expectedEntryName}' not found in '{tarGzPath}'.");
    }

    private static List<string> ListTarGzEntries(string tarGzPath)
    {
        var names = new List<string>();
        using var fs = File.OpenRead(tarGzPath);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var reader = new TarReader(gz);
        while (reader.GetNextEntry() is { } entry)
        {
            names.Add(entry.Name);
        }

        return names;
    }
}
