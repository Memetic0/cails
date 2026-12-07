using System.Buffers.Binary;
using System.Security;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Builds macOS <c>.app</c> bundles (<c>Info.plist</c>, <c>PkgInfo</c>, icon, executable), external entitlements plist, and <c>.dmg</c> disk images.
/// </summary>
public static class MacAppBundlePackager
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    // Valid 1x1 transparent PNG (68 bytes) wrapped inside an Apple 'icns' container ('icp4' chunk).
    private static readonly byte[] MinimalPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAAC0lEQVQI12NgAAIAAAUAAeImBZsAAAAASUVORK5CYII=");

    /// <summary>Generates a <c>.app</c> bundle (and a <c>.dmg</c> when running on macOS with <see cref="PackageFormat.MacDmg"/>).</summary>
    public static string Package(PackageBuildOptions options)
    {
        var (appBundleDir, _) = StageAppBundle(options);
        return options.Format == PackageFormat.MacDmg
            ? CreateDmg(options, appBundleDir)
            : appBundleDir;
    }

    /// <summary>Stages the <c>.app</c> bundle and writes the entitlements plist outside <c>Contents/</c> for strict code signing.</summary>
    public static (string AppBundleDir, string EntitlementsPath) StageAppBundle(PackageBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!File.Exists(options.BinaryPath))
        {
            throw new FileNotFoundException($"Compiled binary not found at '{options.BinaryPath}'.", options.BinaryPath);
        }

        Directory.CreateDirectory(options.OutputDirectory);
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

        var entitlementsPath = Path.Combine(options.OutputDirectory, $"{options.ProjectName}.entitlements.plist");
        File.WriteAllText(entitlementsPath, GenerateEntitlementsPlist(), Utf8NoBom);

        var targetIcon = Path.Combine(resourcesDir, "AppIcon.icns");
        if (!string.IsNullOrWhiteSpace(options.IconPath) && File.Exists(options.IconPath))
        {
            File.Copy(options.IconPath, targetIcon, overwrite: true);
        }
        else
        {
            File.WriteAllBytes(targetIcon, BuildMinimalValidIcns());
        }

        return (appBundleDir, entitlementsPath);
    }

    /// <summary>Wraps a staged (and optionally signed) <c>.app</c> bundle in a compressed <c>.dmg</c> on macOS or emits a POSIX-safe helper script.</summary>
    public static string CreateDmg(PackageBuildOptions options, string appBundleDir)
    {
        var dmgPath = Path.Combine(options.OutputDirectory, $"{options.Slug}-{options.Version}-{options.Architecture}.dmg");
        if (OperatingSystem.IsMacOS())
        {
            var tool = PackagingToolRunner.Run(
                "hdiutil", ["create", "-volname", options.ProjectName, "-srcfolder", appBundleDir, "-ov", "-format", "UDZO", dmgPath],
                options.OutputDirectory, TimeSpan.FromMinutes(2));
            if (!tool.ToolFound) { throw new InvalidOperationException("Required macOS packaging tool 'hdiutil' was not found on PATH."); }
            if (tool.ExitCode != 0 || tool.TimedOut || !File.Exists(dmgPath)) { throw new InvalidOperationException(PackagingToolRunner.FormatFailure("hdiutil", tool)); }
            return dmgPath;
        }

        var helperScript = Path.Combine(options.OutputDirectory, $"create-{options.Slug}-dmg.sh");
        var script = $"#!/bin/sh\nset -eu\nhdiutil create -volname {QuotePosix(options.ProjectName)} -srcfolder {QuotePosix(appBundleDir)} -ov -format UDZO {QuotePosix(dmgPath)}\n";
        File.WriteAllText(helperScript, script, Utf8NoBom);
        SetExecutablePermission(helperScript);
        return appBundleDir;
    }

    /// <summary>Generates a standards-compliant, XML-escaped macOS <c>Contents/Info.plist</c> XML document.</summary>
    public static string GenerateInfoPlist(PackageBuildOptions options)
    {
        var name = XmlEscape(options.ProjectName);
        var appId = XmlEscape(options.ApplicationId);
        var ver = XmlEscape(options.Version);
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
              <key>CFBundleDevelopmentRegion</key>
              <string>en</string>
              <key>CFBundleDisplayName</key>
              <string>{name}</string>
              <key>CFBundleExecutable</key>
              <string>{name}</string>
              <key>CFBundleIconFile</key>
              <string>AppIcon.icns</string>
              <key>CFBundleIdentifier</key>
              <string>{appId}</string>
              <key>CFBundleInfoDictionaryVersion</key>
              <string>6.0</string>
              <key>CFBundleName</key>
              <string>{name}</string>
              <key>CFBundlePackageType</key>
              <string>APPL</string>
              <key>CFBundleShortVersionString</key>
              <string>{ver}</string>
              <key>CFBundleVersion</key>
              <string>{ver}</string>
              <key>LSMinimumSystemVersion</key>
              <string>13.0</string>
              <key>NSHighResolutionCapable</key>
              <true/>
            </dict>
            </plist>
            """;
    }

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

    private static byte[] BuildMinimalValidIcns()
    {
        var chunkLen = 8 + MinimalPngBytes.Length;
        var totalLen = 8 + chunkLen;
        var buf = new byte[totalLen];
        Encoding.ASCII.GetBytes("icns", buf.AsSpan(0, 4));
        BinaryPrimitives.WriteInt32BigEndian(buf.AsSpan(4, 4), totalLen);
        Encoding.ASCII.GetBytes("icp4", buf.AsSpan(8, 4));
        BinaryPrimitives.WriteInt32BigEndian(buf.AsSpan(12, 4), chunkLen);
        MinimalPngBytes.CopyTo(buf.AsSpan(16));
        return buf;
    }

    private static string XmlEscape(string value) => SecurityElement.Escape(value) ?? string.Empty;

    private static string QuotePosix(string value) => $"'{value.Replace("'", "'\\''", StringComparison.Ordinal)}'";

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
}
