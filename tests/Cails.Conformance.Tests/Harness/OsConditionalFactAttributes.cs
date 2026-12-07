using Xunit;

namespace Cails.Conformance.Tests.Harness;

internal sealed class WindowsOnlyFactAttribute : FactAttribute
{
    public WindowsOnlyFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Requires Windows runtime.";
        }
    }
}

internal sealed class MacOSOnlyFactAttribute : FactAttribute
{
    public MacOSOnlyFactAttribute()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Skip = "Requires macOS runtime.";
        }
    }
}

internal sealed class LinuxOnlyFactAttribute : FactAttribute
{
    public LinuxOnlyFactAttribute()
    {
        if (!OperatingSystem.IsLinux())
        {
            Skip = "Requires Linux runtime.";
        }
    }
}

internal sealed class LinuxDisplayFactAttribute : FactAttribute
{
    public LinuxDisplayFactAttribute()
    {
        if (!OperatingSystem.IsLinux())
        {
            Skip = "Requires Linux runtime.";
        }
        else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            Skip = "Requires an active X11 DISPLAY or WAYLAND_DISPLAY (run under xvfb-run).";
        }
    }
}
