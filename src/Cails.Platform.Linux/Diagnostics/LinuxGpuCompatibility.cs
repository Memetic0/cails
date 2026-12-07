using System.Globalization;

namespace Cails.Platform.Linux.Diagnostics;

/// <summary>
/// Detects headless CI, VM, container, WSL, software-GL, and virtual Xvfb environments on Linux and configures
/// WebKitGTK GPU/DMABUF compatibility environment variables prior to GTK initialization.
/// </summary>
public static class LinuxGpuCompatibility
{
    private static readonly string[] VirtualXServers = ["Xvfb", "Xephyr", "Xnest", "Xvnc"];
    private static readonly string[] HypervisorTokens = ["VirtualBox", "VMware", "QEMU", "KVM", "Hyper-V", "Parallels", "Bochs", "Xen"];

    /// <summary>
    /// Applies safe WebKit2GTK rendering fallbacks when running headless, in CI, inside containers, or on virtual GPUs.
    /// </summary>
    /// <returns><see langword="true"/> if WebKit's nested bubblewrap sandbox should remain enabled.</returns>
    public static bool ConfigureAndCheckWebKitSandbox()
    {
        var inContainer = IsContainerOrCi();
        var hasX11 = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"));
        var hasWayland = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

        // If Xvfb set DISPLAY (e.g. :99) while a Wayland socket may be unreachable, prefer X11 cleanly.
        if (hasX11 && hasWayland && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GDK_BACKEND")))
        {
            var xdgRuntime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            var waylandSock = string.IsNullOrWhiteSpace(xdgRuntime)
                ? null
                : Path.Combine(xdgRuntime, Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")!);
            if (waylandSock is null || !File.Exists(waylandSock))
            {
                Environment.SetEnvironmentVariable("GDK_BACKEND", "x11");
            }
        }

        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBKIT_DISABLE_DMABUF_RENDERER"))
            && ShouldDisableDmabufRenderer())
        {
            Environment.SetEnvironmentVariable("WEBKIT_DISABLE_DMABUF_RENDERER", "1");
        }

        if (inContainer && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIBGL_ALWAYS_SOFTWARE")))
        {
            Environment.SetEnvironmentVariable("LIBGL_ALWAYS_SOFTWARE", "1");
        }

        if (string.Equals(Environment.GetEnvironmentVariable("CAILS_WEBKIT_SANDBOX"), "1", StringComparison.Ordinal)) { return true; }
        if (string.Equals(Environment.GetEnvironmentVariable("CAILS_WEBKIT_SANDBOX"), "0", StringComparison.Ordinal)) { return false; }

        return !inContainer && !IsUserNamespaceRestricted();
    }

    internal static bool ShouldDisableDmabufRenderer()
        => IsContainerOrCi()
            || IsWslEnvironment()
            || IsSoftwareGlForced()
            || IsVirtualXDisplay(Environment.GetEnvironmentVariable("DISPLAY"))
            || !HasDrmRenderNode()
            || IsHypervisorDmi();

    internal static bool IsVirtualXDisplay(string? display)
    {
        if (string.IsNullOrWhiteSpace(display) || !display.StartsWith(':')) { return false; }
        var colon = display.AsSpan(1);
        var dot = colon.IndexOf('.');
        var numSpan = dot >= 0 ? colon[..dot] : colon;
        if (!int.TryParse(numSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var displayNum)) { return false; }

        try
        {
            var lockFile = $"/tmp/.X{displayNum}-lock";
            if (!File.Exists(lockFile)) { return false; }
            var pidText = File.ReadAllText(lockFile).Trim();
            if (!int.TryParse(pidText, NumberStyles.None, CultureInfo.InvariantCulture, out var pid)) { return false; }
            var commPath = $"/proc/{pid}/comm";
            if (!File.Exists(commPath)) { return false; }
            var comm = File.ReadAllText(commPath).Trim();
            return VirtualXServers.Any(v => string.Equals(comm, v, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool IsContainerOrCi()
        => File.Exists("/.dockerenv")
            || File.Exists("/run/.containerenv")
            || string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

    private static bool IsWslEnvironment()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WSL_DISTRO_NAME"))) { return true; }
        try { return File.Exists("/proc/version") && File.ReadAllText("/proc/version").Contains("microsoft", StringComparison.OrdinalIgnoreCase); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool IsSoftwareGlForced()
        => string.Equals(Environment.GetEnvironmentVariable("LIBGL_ALWAYS_SOFTWARE"), "1", StringComparison.Ordinal);

    private static bool HasDrmRenderNode()
    {
        try { return Directory.Exists("/dev/dri") && Directory.EnumerateFiles("/dev/dri", "renderD*").Any(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool IsHypervisorDmi()
    {
        foreach (var path in new[] { "/sys/class/dmi/id/product_name", "/sys/class/dmi/id/sys_vendor" })
        {
            try
            {
                if (!File.Exists(path)) { continue; }
                var val = File.ReadAllText(path);
                if (HypervisorTokens.Any(t => val.Contains(t, StringComparison.OrdinalIgnoreCase))) { return true; }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        return false;
    }

    private static bool IsUserNamespaceRestricted()
    {
        try { return File.ReadAllText("/proc/self/status").Contains("NoNewPrivs:\t1", StringComparison.Ordinal); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
    }
}
