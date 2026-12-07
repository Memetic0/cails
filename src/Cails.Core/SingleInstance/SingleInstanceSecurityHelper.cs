using System.Security.Cryptography;
using System.Text;

namespace Cails.Core.SingleInstance;

internal static class SingleInstanceSecurityHelper
{
    private const UnixFileMode Mode0700 = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode Mode0600 = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public static string ResolveAndPrepareDirectory(string? requestedDirectory)
    {
        var dir = string.IsNullOrWhiteSpace(requestedDirectory) ? ResolveDefaultUserDirectory() : Path.GetFullPath(requestedDirectory);
        if (!Directory.Exists(dir))
        {
            if (!OperatingSystem.IsWindows()) { Directory.CreateDirectory(dir, Mode0700); }
            else { Directory.CreateDirectory(dir); }
        }

        if (IsSymlink(dir))
        {
            throw new UnauthorizedAccessException($"Single-instance socket directory '{dir}' cannot be a symbolic link.");
        }

        if (!OperatingSystem.IsWindows()) { File.SetUnixFileMode(dir, Mode0700); }
        return dir;
    }

    public static string CreateAndWriteToken(string tokenPath)
    {
        TryDeleteFile(tokenPath);
        Span<byte> random = stackalloc byte[16];
        RandomNumberGenerator.Fill(random);
        var token = Convert.ToHexString(random).ToLowerInvariant();
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.Read };
        if (!OperatingSystem.IsWindows()) { options.UnixCreateMode = Mode0600; }
        using (var fs = new FileStream(tokenPath, options)) { fs.Write(Encoding.UTF8.GetBytes(token)); }
        SetOwnerOnlyFileMode(tokenPath);
        return token;
    }

    public static async Task<string?> WaitForTokenAsync(string tokenPath, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var token = TryReadToken(tokenPath);
            if (!string.IsNullOrEmpty(token)) { return token; }
            await Task.Delay(25, ct).ConfigureAwait(false);
        }

        return TryReadToken(tokenPath);
    }

    public static bool TokensMatch(string? expected, string? provided)
    {
        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(provided)) { return false; }
        var a = Encoding.UTF8.GetBytes(expected);
        var b = Encoding.UTF8.GetBytes(provided);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public static void SetOwnerOnlyFileMode(string path)
    {
        if (!OperatingSystem.IsWindows()) { File.SetUnixFileMode(path, Mode0600); }
    }

    public static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) { File.Delete(path); } }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string? TryReadToken(string tokenPath)
    {
        try { return File.Exists(tokenPath) && !IsSymlink(tokenPath) ? File.ReadAllText(tokenPath, Encoding.UTF8).Trim() : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static string ResolveDefaultUserDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return !string.IsNullOrWhiteSpace(localAppData)
                ? Path.Combine(localAppData, "Cails", "SingleInstance")
                : Path.Combine(Path.GetTempPath(), $"cails-{SanitizeSegment(Environment.UserName)}");
        }

        var xdgRuntime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (!string.IsNullOrWhiteSpace(xdgRuntime) && Path.IsPathRooted(xdgRuntime) && Directory.Exists(xdgRuntime) && !IsSymlink(xdgRuntime))
        {
            return Path.Combine(xdgRuntime, "cails");
        }

        return Path.Combine(Path.GetTempPath(), $"cails-{ResolveUnixUserSegment()}");
    }

    private static bool IsSymlink(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch (IOException) { return false; }
    }

    private static string ResolveUnixUserSegment()
    {
        try
        {
            if (OperatingSystem.IsLinux() && File.Exists("/proc/self/status"))
            {
                foreach (var line in File.ReadLines("/proc/self/status"))
                {
                    if (line.StartsWith("Uid:", StringComparison.Ordinal))
                    {
                        var parts = line.Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 3) { return $"u{parts[2]}"; }
                    }
                }
            }
        }
        catch (IOException) { }

        return SanitizeSegment(Environment.UserName);
    }

    private static string SanitizeSegment(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) { return "user"; }
        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw) { if (char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_') { sb.Append(ch); } }
        return sb.Length > 0 ? sb.ToString() : "user";
    }
}
