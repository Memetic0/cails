using System.Runtime.InteropServices;
using Cails.Platform.Windows.Interop;

namespace Cails.Platform.Windows.WebView;

/// <summary>
/// Static WebView2 loader P/Invoke boundary, Evergreen runtime locator, and URI normalization helpers for Windows.
/// </summary>
public static unsafe partial class WebView2StaticInterop
{
    private const string EvergreenClientGuid = "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";

    /// <summary>Virtual secure-context origin used for in-memory <c>WebResourceRequested</c> filtering on WebView2.</summary>
    public const string VirtualHostOrigin = "https://cails.localhost/";

    /// <summary>Wildcard resource filter matching all in-memory Cails asset requests on WebView2.</summary>
    public const string ResourceFilterPattern = "https://cails.localhost/*";

    /// <summary>HRESULT returned by <c>CreateCoreWebView2EnvironmentWithOptions</c> when Edge WebView2 Runtime is absent.</summary>
    public const int HResultRuntimeNotFound = unchecked((int)0x80070002);

    /// <summary>Returns <see langword="true"/> when <paramref name="hresult"/> indicates a missing WebView2 Runtime installation.</summary>
    public static bool IsRuntimeMissingHResult(int hresult) => hresult == HResultRuntimeNotFound;

    /// <summary>Formats a user-facing recovery message directing installation of the Evergreen WebView2 Runtime.</summary>
    public static string GetMissingRuntimeGuidance()
        => "Microsoft Edge WebView2 Runtime was not found. Install the Evergreen WebView2 Runtime from https://developer.microsoft.com/microsoft-edge/webview2/.";

    /// <summary>
    /// Normalizes a Cails virtual URI (<c>cails://app/...</c>) into the WebView2 secure-context virtual host
    /// (<c>https://cails.localhost/...</c>) while passing HTTP/HTTPS origins through unchanged.
    /// </summary>
    public static Uri NormalizeWebView2Uri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (string.Equals(uri.Scheme, "cails", StringComparison.OrdinalIgnoreCase)
            && string.Equals(uri.Host, "app", StringComparison.OrdinalIgnoreCase))
        {
            var pathAndQuery = string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery;
            return new Uri($"https://cails.localhost{pathAndQuery}{uri.Fragment}");
        }

        return uri;
    }

    internal static bool TryCreateEnvironment(string? userDataFolder, nint environmentCompletedHandler, out int hresult)
    {
        hresult = HResultRuntimeNotFound;
        if (!OperatingSystem.IsWindows()) { return false; }

        if (TryLocateEvergreenEmbeddedDll() is { } embeddedDll && NativeLibrary.TryLoad(embeddedDll, out var lib))
        {
            if (NativeLibrary.TryGetExport(lib, "CreateCoreWebView2EnvironmentWithOptions", out var export))
            {
                var fn = (delegate* unmanaged[Stdcall]<char*, char*, nint, nint, int>)export;
                var browserDir = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(embeddedDll)));
                fixed (char* bPtr = browserDir)
                fixed (char* uPtr = userDataFolder)
                {
                    hresult = fn(bPtr, uPtr, 0, environmentCompletedHandler);
                    return hresult == 0;
                }
            }
        }

        try
        {
            hresult = CreateEnvironmentWithOptions(null, userDataFolder, 0, environmentCompletedHandler);
            return hresult == 0;
        }
        catch (DllNotFoundException)
        {
            hresult = HResultRuntimeNotFound;
            return false;
        }
    }

    private static string? TryLocateEvergreenEmbeddedDll()
    {
        var archFolder = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            _ => "x64",
        };

        var subKeys = new[]
        {
            $@"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{EvergreenClientGuid}",
            $@"SOFTWARE\Microsoft\EdgeUpdate\Clients\{EvergreenClientGuid}",
        };

        foreach (var root in new[] { Advapi32Interop.HKeyLocalMachine, Advapi32Interop.HKeyCurrentUser })
        {
            foreach (var key in subKeys)
            {
                var version = Advapi32Interop.TryReadString(root, key, "pv");
                if (string.IsNullOrWhiteSpace(version) || version == "0.0.0.0") { continue; }
                var baseDir = root == Advapi32Interop.HKeyLocalMachine
                    ? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
                    : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var candidate = Path.Combine(
                    baseDir, "Microsoft", "EdgeWebView", "Application", version, "EBWebView", archFolder, "EmbeddedBrowserWebView.dll");
                if (File.Exists(candidate)) { return candidate; }
            }
        }

        return null;
    }

    [LibraryImport("WebView2Loader", EntryPoint = "CreateCoreWebView2EnvironmentWithOptions", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int CreateEnvironmentWithOptions(
        string? browserExecutableFolder,
        string? userDataFolder,
        nint environmentOptions,
        nint environmentCompletedHandler);
}
