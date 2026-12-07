using System.Diagnostics;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Builds macOS <c>.app</c> bundles (<c>Info.plist</c>, <c>PkgInfo</c>, entitlements, icon, executable) and optional <c>.dmg</c> disk images.
/// </summary>
public static class MacAppBundlePackager
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly byte[] MinimalIcnsHeader = [(byte)'i', (byte)'c', (byte)'n', (byte)'s', 0x00, 0x00, 0x00, 0x08];

    /// <summary>Generates a <c>.app</c> bundle (and a <c>.dmg</c> when running on macOS with <see cref="PackageFormat.MacDmg"/>).</summary>
    public static string Package(PackageBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!File.Exists(options.BinaryPath))
        {
            throw new FileNotFoundException($"Compiled binary not found at '{options.BinaryPath}'.", options.BinaryPath);
        }

        var appBundleDir = Path.Combine(options.OutputDirectory, $"{options.ProjectName}.app");
        var contentsDir = Path.Combine(appBundleDir, "Contents");
        var macOsDir = Path.Combine(contentsDir, "MacOS");
        var resourcesDir = Path.Combine(contentsDir, "Resources");

        Directory.CreateDirectory(macOsDir);
        Directory.CreateDirectory(resourcesDir);

        var targetExe = Path.Combine(macOsDir, options.ProjectName);
        File.Copy(options.BinaryPath, targetExe, overwrite: true);
        SetExecutablePermission(targetExe);

        File.WriteAllText(Path.Combine(contentsDir, "PkgInfo"), "APPL????", Utf8NoBom);
        File.WriteAllText(Path.Combine(contentsDir, "Info.plist"), GenerateInfoPlist(options), Utf8NoBom);
        File.WriteAllText(Path.Combine(contentsDir, "entitlements.plist"), GenerateEntitlementsPlist(), Utf8NoBom);

        var targetIcon = Path.Combine(resourcesDir, "AppIcon.icns");
        if (!string.IsNullOrWhiteSpace(options.IconPath) && File.Exists(options.IconPath))
        {
            File.Copy(options.IconPath, targetIcon, overwrite: true);
        }
        else
        {
            File.WriteAllBytes(targetIcon, MinimalIcnsHeader);
        }

        if (options.Format != PackageFormat.MacDmg)
        {
            return appBundleDir;
        }

        var dmgPath = Path.Combine(options.OutputDirectory, $"{options.Slug}-{options.Version}-{options.Architecture}.dmg");
        if (OperatingSystem.IsMacOS() && TryRunHdiutil(appBundleDir, options.ProjectName, dmgPath))
        {
            return dmgPath;
        }

        var helperScript = Path.Combine(options.OutputDirectory, $"create-{options.Slug}-dmg.sh");
        File.WriteAllText(
            helperScript,
            $"#!/bin/sh\nset -eu\nhdiutil create -volname \"{options.ProjectName}\" -srcfolder \"{appBundleDir}\" -ov -format UDZO \"{dmgPath}\"\n",
            Utf8NoBom);
        SetExecutablePermission(helperScript);
        return appBundleDir;
    }

    /// <summary>Generates a standards-compliant macOS <c>Contents/Info.plist</c> XML document.</summary>
    public static string GenerateInfoPlist(PackageBuildOptions options) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>CFBundleDevelopmentRegion</key>
          <string>en</string>
          <key>CFBundleDisplayName</key>
          <string>{options.ProjectName}</string>
          <key>CFBundleExecutable</key>
          <string>{options.ProjectName}</string>
          <key>CFBundleIconFile</key>
          <string>AppIcon.icns</string>
          <key>CFBundleIdentifier</key>
          <string>{options.ApplicationId}</string>
          <key>CFBundleInfoDictionaryVersion</key>
          <string>6.0</string>
          <key>CFBundleName</key>
          <string>{options.ProjectName}</string>
          <key>CFBundlePackageType</key>
          <string>APPL</string>
          <key>CFBundleShortVersionString</key>
          <string>{options.Version}</string>
          <key>CFBundleVersion</key>
          <string>{options.Version}</string>
          <key>LSMinimumSystemVersion</key>
          <string>13.0</string>
          <key>NSHighResolutionCapable</key>
          <true/>
        </dict>
        </plist>
        """;

    /// <summary>Generates hardened-runtime macOS entitlements suitable for WKWebView NativeAOT apps.</summary>
    public static string GenerateEntitlementsPlist() => """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>com.apple.security.cs.allow-jit</key>
          <true/>
          <key>com.apple.security.cs.allow-unsigned-executable-memory</key>
          <true/>
          <key>com.apple.security.network.client</key>
          <false/>
        </dict>
        </plist>
        """;

    private static void SetExecutablePermission(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }
    }

    private static bool TryRunHdiutil(string srcFolder, string volumeName, string dmgPath)
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo(
                "hdiutil",
                $"create -volname \"{volumeName}\" -srcfolder \"{srcFolder}\" -ov -format UDZO \"{dmgPath}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (proc is null) { return false; }
            proc.WaitForExit(120_000);
            return proc.ExitCode == 0;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
