using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.WebView;

/// <summary>
/// Static WebView2 loader P/Invoke boundary and runtime availability diagnostics for Windows.
/// </summary>
public static partial class WebView2StaticInterop
{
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

    [LibraryImport("WebView2Loader", EntryPoint = "CreateCoreWebView2EnvironmentWithOptions", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial int CreateEnvironmentWithOptions(
        string? browserExecutableFolder,
        string? userDataFolder,
        nint environmentOptions,
        nint environmentCompletedHandler);
}
