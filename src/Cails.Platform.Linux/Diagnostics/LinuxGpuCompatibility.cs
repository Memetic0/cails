namespace Cails.Platform.Linux.Diagnostics;

/// <summary>
/// Detects headless CI, VM, container, and Xvfb environments on Linux and configures WebKitGTK GPU/DMABUF
/// compatibility environment variables prior to GTK initialization.
/// </summary>
public static class LinuxGpuCompatibility
{
    /// <summary>
    /// Applies safe WebKit2GTK rendering fallbacks when running headless, in CI, or inside containers.
    /// </summary>
    /// <returns><see langword="true"/> if WebKit's nested bubblewrap sandbox should remain enabled.</returns>
    public static bool ConfigureAndCheckWebKitSandbox()
    {
        var inContainer = File.Exists("/.dockerenv")
            || File.Exists("/run/.containerenv")
            || string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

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

        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBKIT_DISABLE_DMABUF_RENDERER")))
        {
            Environment.SetEnvironmentVariable("WEBKIT_DISABLE_DMABUF_RENDERER", "1");
        }

        if (inContainer && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LIBGL_ALWAYS_SOFTWARE")))
        {
            Environment.SetEnvironmentVariable("LIBGL_ALWAYS_SOFTWARE", "1");
        }

        if (string.Equals(Environment.GetEnvironmentVariable("CAILS_WEBKIT_SANDBOX"), "1", StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(Environment.GetEnvironmentVariable("CAILS_WEBKIT_SANDBOX"), "0", StringComparison.Ordinal))
        {
            return false;
        }

        // Disable nested bwrap sandbox inside containers/CI/outer sandboxes where unprivileged userns may be blocked.
        return !inContainer && !IsUserNamespaceRestricted();
    }

    private static bool IsUserNamespaceRestricted()
    {
        try
        {
            var procStatus = File.ReadAllText("/proc/self/status");
            // When running inside a nested container/sandbox (NoNewPrivs: 1), WebKit's bwrap cannot create nested namespaces.
            return procStatus.Contains("NoNewPrivs:\t1", StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }
}
