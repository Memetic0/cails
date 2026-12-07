using System.Runtime.InteropServices;

namespace Cails.Platform.Linux.Interop;

internal static unsafe partial class LinuxWebKitInterop
{
    private const string Lib = "cails_linux";

    [LibraryImport(Lib, EntryPoint = "cails_wk_context_create")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint CreateContext(
        int enableSandbox,
        delegate* unmanaged[Cdecl]<nint, nint, byte*, byte*, nint, void> schemeCb,
        nint userData);

    [LibraryImport(Lib, EntryPoint = "cails_gtk_window_get_webview")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial nint GetWindowWebView(nint windowPeer);

    [LibraryImport(Lib, EntryPoint = "cails_wk_context_destroy")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void DestroyContext(nint context);

    [LibraryImport(Lib, EntryPoint = "cails_wk_scheme_finish", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void FinishSchemeRequest(
        nint schemeReq,
        int statusCode,
        string contentType,
        byte* bodyPtr,
        int bodyLen,
        string? cspHeader,
        string? etagHeader);

    [LibraryImport(Lib, EntryPoint = "cails_wk_webview_add_start_script", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void AddDocumentStartScript(nint handle, string script);

    [LibraryImport(Lib, EntryPoint = "cails_wk_webview_navigate", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Navigate(nint handle, string uri);

    [LibraryImport(Lib, EntryPoint = "cails_wk_webview_reload")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void Reload(nint handle);

    [LibraryImport(Lib, EntryPoint = "cails_wk_webview_eval_js", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void EvaluateJavaScript(nint handle, string script);

    [LibraryImport(Lib, EntryPoint = "cails_wk_webview_open_devtools")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    internal static partial void OpenDevTools(nint handle);
}
