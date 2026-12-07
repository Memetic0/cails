namespace Cails.Cli.Packaging.Types;

/// <summary>
/// Supported OS distribution bundle and installer formats produced by <c>cails package</c>.
/// </summary>
public enum PackageFormat
{
    /// <summary>Automatically selects the native distribution format for the current host OS.</summary>
    Auto = 0,

    /// <summary>Windows portable directory with DPI-aware manifest and embedded version resources.</summary>
    WindowsPortable = 1,

    /// <summary>Windows NSIS installer script (<c>.nsi</c>) and compiled setup executable when <c>makensis</c> is installed.</summary>
    WindowsNsis = 2,

    /// <summary>macOS <c>.app</c> application bundle with <c>Info.plist</c>, icon, and entitlements.</summary>
    MacApp = 3,

    /// <summary>macOS <c>.app</c> bundle wrapped in a compressed <c>.dmg</c> disk image.</summary>
    MacDmg = 4,

    /// <summary>Linux Debian <c>.deb</c> package containing binary, desktop entry, and hicolor icon.</summary>
    LinuxDeb = 5,

    /// <summary>Linux freedesktop <c>.AppDir</c> / AppImage layout with <c>AppRun</c> launcher.</summary>
    LinuxAppImage = 6,

    /// <summary>Windows MSIX package layout (<c>AppxManifest.xml</c>) and compiled <c>.msix</c> archive when <c>makeappx</c> is installed.</summary>
    WindowsMsix = 7,
}
