using System.Runtime.InteropServices;
using System.Text;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Linux.Dispatching;
using Cails.Platform.Linux.Interop;
using Cails.Platform.Linux.Windowing;

namespace Cails.Platform.Linux.WebView;

internal static class LinuxSchemeRequestBridge
{
    public static unsafe void Dispatch(
        nint schemeReq,
        byte* methodPtr,
        byte* uriPtr,
        LinuxWindowHandle? targetWin,
        LinuxUiDispatcher dispatcher)
    {
        if (targetWin is null)
        {
            FinishRaw(schemeReq, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("No active window"), null, null);
            return;
        }

        var method = Marshal.PtrToStringUTF8((nint)methodPtr) ?? "GET";
        var uriStr = Marshal.PtrToStringUTF8((nint)uriPtr) ?? "cails://app/";
        var uri = Uri.TryCreate(uriStr, UriKind.Absolute, out var parsed) ? parsed : new Uri("cails://app/");
        var request = new WebViewAssetRequest(method, uri, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        var args = new WebViewAssetRequestedEventArgs(targetWin.Id, request);

        targetWin.LinuxWebView.RaiseAssetRequest(args);
        _ = CompleteAsync(schemeReq, args, dispatcher);
    }

    public static void TryFinishFault(nint req)
    {
        try { FinishRaw(req, 500, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Scheme callback fault"), null, null); }
        catch { /* Best-effort native fault finish. */ }
    }

    public static unsafe void FinishRaw(
        nint req,
        int status,
        string contentType,
        ReadOnlySpan<byte> body,
        string? csp,
        string? etag)
    {
        fixed (byte* ptr = body)
        {
            LinuxWebKitInterop.FinishSchemeRequest(req, status, contentType, ptr, body.Length, csp, etag);
        }
    }

    private static async Task CompleteAsync(nint schemeReq, WebViewAssetRequestedEventArgs args, LinuxUiDispatcher dispatcher)
    {
        WebViewAssetResponse response;
        try
        {
            response = args.Response
                ?? (args.ResponseProvider is not null
                    ? await args.ResponseProvider(CancellationToken.None).ConfigureAwait(false)
                    : new WebViewAssetResponse(404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not Found")));
        }
        catch (Exception)
        {
            response = new WebViewAssetResponse(500, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Asset pipeline error"));
        }

        dispatcher.Post(() =>
        {
            string? csp = null;
            string? etag = null;
            response.Headers?.TryGetValue("Content-Security-Policy", out csp);
            response.Headers?.TryGetValue("ETag", out etag);
            FinishRaw(schemeReq, response.StatusCode, response.ContentType, response.Body.Span, csp, etag);
        });
    }
}
