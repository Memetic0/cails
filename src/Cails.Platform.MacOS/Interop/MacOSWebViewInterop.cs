using System.Runtime.InteropServices;

namespace Cails.Platform.MacOS.Interop;

internal static unsafe partial class MacOSWebViewInterop
{
    private const string LibraryName = "cails_macos";

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_webview_navigate", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Navigate(nint handle, string uri);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_webview_reload")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Reload(nint handle);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_webview_add_document_start_script", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void AddDocumentStartScript(nint handle, string script);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_webview_eval_js", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void EvaluateJavaScript(nint handle, string script);

    [LibraryImport(LibraryName, EntryPoint = "cails_mac_scheme_finish", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void FinishSchemeTask(
        nint taskPtr,
        int statusCode,
        string contentType,
        byte* data,
        int length,
        string? headerNames,
        string? headerValues);
}
