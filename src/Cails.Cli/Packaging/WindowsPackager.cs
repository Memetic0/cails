using System.Security;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Generates Windows DPI-aware (<c>PerMonitorV2</c>) manifests, portable staging layouts, and NSIS installer scripts.
/// </summary>
public static class WindowsPackager
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Packages a Windows executable with DPI manifest and optional NSIS installer script.</summary>
    public static string Package(PackageBuildOptions options)
    {
        var (stageDir, stagedExe) = StagePortable(options);
        return options.Format == PackageFormat.WindowsNsis
            ? BuildNsisInstaller(options, stagedExe)
            : stageDir;
    }

    /// <summary>Stages the Windows executable, <c>PerMonitorV2</c> DPI manifest, and optional icon.</summary>
    public static (string StageDir, string StagedExePath) StagePortable(PackageBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!File.Exists(options.BinaryPath))
        {
            throw new FileNotFoundException($"Compiled binary not found at '{options.BinaryPath}'.", options.BinaryPath);
        }

        var stageDir = Path.Combine(options.OutputDirectory, $"{options.Slug}-win-{options.Architecture}");
        Directory.CreateDirectory(stageDir);

        var exeFileName = options.ProjectName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? options.ProjectName
            : $"{options.ProjectName}.exe";
        var stagedExe = Path.Combine(stageDir, exeFileName);
        File.Copy(options.BinaryPath, stagedExe, overwrite: true);

        var manifestPath = Path.Combine(stageDir, $"{exeFileName}.manifest");
        File.WriteAllText(manifestPath, GenerateDpiManifest(options.ApplicationId, options.Version), Utf8NoBom);

        if (!string.IsNullOrWhiteSpace(options.IconPath) && File.Exists(options.IconPath))
        {
            File.Copy(options.IconPath, Path.Combine(stageDir, "app.ico"), overwrite: true);
        }

        return (stageDir, stagedExe);
    }

    /// <summary>Emits the NSIS script and compiles it with <c>makensis</c> when installed, throwing if <c>makensis</c> fails.</summary>
    public static string BuildNsisInstaller(PackageBuildOptions options, string stagedExePath)
    {
        var nsiPath = Path.Combine(options.OutputDirectory, $"{options.Slug}-{options.Version}-setup.nsi");
        var installerExe = Path.Combine(options.OutputDirectory, $"{options.Slug}-{options.Version}-{options.Architecture}-setup.exe");
        File.WriteAllText(nsiPath, GenerateNsisScript(options, stagedExePath, installerExe), Utf8NoBom);

        var tool = PackagingToolRunner.Run("makensis", [nsiPath], options.OutputDirectory, TimeSpan.FromMinutes(2));
        if (tool.ToolFound)
        {
            if (tool.ExitCode != 0 || tool.TimedOut || !File.Exists(installerExe))
            {
                throw new InvalidOperationException(PackagingToolRunner.FormatFailure("makensis", tool));
            }

            return installerExe;
        }

        return nsiPath;
    }

    /// <summary>Generates an XML-escaped Windows <c>PerMonitorV2</c> DPI-aware application manifest.</summary>
    public static string GenerateDpiManifest(string applicationId, string version)
    {
        var fourPart = SecurityElement.Escape(NormalizeFourPartVersion(version)) ?? "0.3.0.0";
        var safeId = SecurityElement.Escape(applicationId) ?? string.Empty;
        return $$"""
            <?xml version="1.0" encoding="utf-8"?>
            <assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
              <assemblyIdentity version="{{fourPart}}" name="{{safeId}}" />
              <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
                <application>
                  <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}" />
                </application>
              </compatibility>
              <application xmlns="urn:schemas-microsoft-com:asm.v3">
                <windowsSettings>
                  <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/pm</dpiAware>
                  <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness>
                  <longPathAware xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">true</longPathAware>
                </windowsSettings>
              </application>
            </assembly>
            """;
    }

    /// <summary>Generates a modern MUI2 NSIS installer script with Start Menu shortcuts and uninstaller registry keys.</summary>
    public static string GenerateNsisScript(PackageBuildOptions options, string stagedExePath, string outputInstallerPath)
    {
        var name = EscapeNsis(options.ProjectName);
        var ver = EscapeNsis(options.Version);
        var appId = EscapeNsis(options.ApplicationId);
        var exeName = EscapeNsis(Path.GetFileName(stagedExePath));
        var staged = EscapeNsis(stagedExePath);
        var outPath = EscapeNsis(outputInstallerPath);
        return $"""
            !include "MUI2.nsh"
            Name "{name} {ver}"
            OutFile "{outPath}"
            InstallDir "$LOCALAPPDATA\Programs\{name}"
            RequestExecutionLevel user

            !insertmacro MUI_PAGE_WELCOME
            !insertmacro MUI_PAGE_DIRECTORY
            !insertmacro MUI_PAGE_INSTFILES
            !insertmacro MUI_PAGE_FINISH
            !insertmacro MUI_LANGUAGE "English"

            Section "Install"
              SetOutPath "$INSTDIR"
              File "{staged}"
              File "{staged}.manifest"
              WriteUninstaller "$INSTDIR\Uninstall.exe"
              CreateDirectory "$SMPROGRAMS\{name}"
              CreateShortCut "$SMPROGRAMS\{name}\{name}.lnk" "$INSTDIR\{exeName}"
              WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\{appId}" "DisplayName" "{name}"
              WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\{appId}" "DisplayVersion" "{ver}"
              WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\{appId}" "UninstallString" "$\"$INSTDIR\Uninstall.exe$\""
            SectionEnd

            Section "Uninstall"
              Delete "$INSTDIR\{exeName}"
              Delete "$INSTDIR\{exeName}.manifest"
              Delete "$INSTDIR\Uninstall.exe"
              Delete "$SMPROGRAMS\{name}\{name}.lnk"
              RMDir "$SMPROGRAMS\{name}"
              RMDir "$INSTDIR"
              DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\{appId}"
            SectionEnd
            """;
    }

    internal static string NormalizeFourPartVersion(string version)
    {
        var core = version.Split('-', '+')[0];
        var parts = core.Split('.', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "0.3.0.0",
            1 => $"{parts[0]}.0.0.0",
            2 => $"{parts[0]}.{parts[1]}.0.0",
            3 => $"{parts[0]}.{parts[1]}.{parts[2]}.0",
            _ => $"{parts[0]}.{parts[1]}.{parts[2]}.{parts[3]}",
        };
    }

    private static string EscapeNsis(string value)
        => value.Replace('\r', ' ').Replace('\n', ' ').Replace('\0', ' ').Replace("\"", "$\\\"", StringComparison.Ordinal);
}
