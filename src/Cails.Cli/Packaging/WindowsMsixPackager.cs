using System.Security;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Stages Windows MSIX package layouts (<c>AppxManifest.xml</c> + executable + assets) and packs <c>.msix</c> when <c>makeappx</c> is installed.
/// </summary>
public static class WindowsMsixPackager
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly byte[] MinimalPngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0B, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x60, 0x00, 0x02, 0x00,
        0x00, 0x05, 0x00, 0x01, 0xE2, 0x26, 0x05, 0x9B,
        0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44,
        0xAE, 0x42, 0x60, 0x82,
    ];

    /// <summary>Stages the MSIX directory and compiles a <c>.msix</c> archive when <c>makeappx</c> is available.</summary>
    public static string Package(PackageBuildOptions options)
    {
        var (stageDir, _) = StageLayout(options);
        return PackMsix(options, stageDir);
    }

    /// <summary>Stages the MSIX directory with <c>AppxManifest.xml</c>, executable, and PNG logo assets.</summary>
    public static (string StageDir, string StagedExePath) StageLayout(PackageBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!File.Exists(options.BinaryPath))
        {
            throw new FileNotFoundException($"Compiled binary not found at '{options.BinaryPath}'.", options.BinaryPath);
        }

        var stageDir = Path.Combine(options.OutputDirectory, $"{options.Slug}-msix-{options.Architecture}");
        var assetsDir = Path.Combine(stageDir, "Assets");
        Directory.CreateDirectory(assetsDir);

        var exeName = options.ProjectName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? options.ProjectName
            : $"{options.ProjectName}.exe";
        var stagedExe = Path.Combine(stageDir, exeName);
        File.Copy(options.BinaryPath, stagedExe, overwrite: true);

        var iconBytes = !string.IsNullOrWhiteSpace(options.IconPath)
            && File.Exists(options.IconPath)
            && options.IconPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            ? File.ReadAllBytes(options.IconPath)
            : MinimalPngBytes;

        File.WriteAllBytes(Path.Combine(assetsDir, "StoreLogo.png"), iconBytes);
        File.WriteAllBytes(Path.Combine(assetsDir, "Square44x44Logo.png"), iconBytes);
        File.WriteAllBytes(Path.Combine(assetsDir, "Square150x150Logo.png"), iconBytes);

        File.WriteAllText(Path.Combine(stageDir, "AppxManifest.xml"), GenerateAppxManifest(options, exeName), Utf8NoBom);
        return (stageDir, stagedExe);
    }

    /// <summary>Invokes <c>makeappx pack</c> when installed, throwing if <c>makeappx</c> fails.</summary>
    public static string PackMsix(PackageBuildOptions options, string stageDir)
    {
        var msixPath = Path.Combine(options.OutputDirectory, $"{options.Slug}-{options.Version}-{options.Architecture}.msix");
        var tool = PackagingToolRunner.Run(
            "makeappx",
            ["pack", "/d", stageDir, "/p", msixPath, "/o"],
            options.OutputDirectory,
            TimeSpan.FromMinutes(2));

        if (tool.ToolFound)
        {
            if (tool.ExitCode != 0 || tool.TimedOut || !File.Exists(msixPath))
            {
                throw new InvalidOperationException(PackagingToolRunner.FormatFailure("makeappx", tool));
            }

            return msixPath;
        }

        return stageDir;
    }

    /// <summary>Generates an XML-escaped <c>AppxManifest.xml</c> targeting Windows 10/11 desktop full-trust execution.</summary>
    public static string GenerateAppxManifest(PackageBuildOptions options, string executableName)
    {
        var identityName = XmlEscape(options.ApplicationId);
        var displayName = XmlEscape(options.ProjectName);
        var description = XmlEscape(options.Description);
        var version = XmlEscape(WindowsPackager.NormalizeFourPartVersion(options.Version));
        var arch = MapMsixArchitecture(options.Architecture);
        var exe = XmlEscape(executableName);
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
                     xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
                     IgnorableNamespaces="uap rescap">
              <Identity Name="{identityName}" Publisher="CN=Cails" Version="{version}" ProcessorArchitecture="{arch}" />
              <Properties>
                <DisplayName>{displayName}</DisplayName>
                <PublisherDisplayName>{displayName}</PublisherDisplayName>
                <Logo>Assets\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Resources>
                <Resource Language="en-us" />
              </Resources>
              <Applications>
                <Application Id="App" Executable="{exe}" EntryPoint="Windows.FullTrustApplication">
                  <uap:VisualElements DisplayName="{displayName}"
                                      Description="{description}"
                                      BackgroundColor="transparent"
                                      Square150x150Logo="Assets\Square150x150Logo.png"
                                      Square44x44Logo="Assets\Square44x44Logo.png" />
                </Application>
              </Applications>
              <Capabilities>
                <rescap:Capability Name="runFullTrust" />
              </Capabilities>
            </Package>
            """;
    }

    private static string MapMsixArchitecture(string arch) => arch.ToLowerInvariant() switch
    {
        "arm64" or "aarch64" => "arm64",
        "x86" => "x86",
        _ => "x64",
    };

    private static string XmlEscape(string value) => SecurityElement.Escape(value) ?? string.Empty;
}
