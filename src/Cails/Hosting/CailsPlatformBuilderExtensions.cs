using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Linux.Hosting;
using Cails.Platform.MacOS.Hosting;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Windows.Hosting;

namespace Cails.Hosting;

/// <summary>
/// Platform selection helpers for wiring the native OS desktop backend into a <see cref="CailsAppBuilder"/>.
/// </summary>
public static class CailsPlatformBuilderExtensions
{
    /// <summary>
    /// Registers the default native desktop <see cref="IPlatformHost"/> for the current operating system
    /// (Windows WebView2, macOS WKWebView, or Linux WebKit2GTK), or <see cref="MockPlatformHost"/> when
    /// <paramref name="forceHeadlessMock"/> is <see langword="true"/> or the OS is unsupported.
    /// </summary>
    public static CailsAppBuilder UseDefaultPlatform(this CailsAppBuilder builder, bool forceHeadlessMock = false)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (forceHeadlessMock)
        {
            return builder.UsePlatform(new MockPlatformHost());
        }

        IPlatformHost host = OperatingSystem.IsWindows()
            ? new WindowsPlatformHost()
            : OperatingSystem.IsMacOS()
                ? new MacOSPlatformHost()
                : OperatingSystem.IsLinux()
                    ? new LinuxPlatformHost()
                    : new MockPlatformHost();

        return builder.UsePlatform(host);
    }
}
