# Cails Security Model

Cails is designed from the ground up for **zero-network local execution**, strict origin isolation, capability-scoped binary transfers, and redacted build/signing pipelines.

## Zero Open Network Ports

In production builds, Cails opens **zero TCP or UDP listening sockets**. Frontend HTML, JS, CSS, and binary assets are pre-compressed with Brotli at compile time into MSBuild `<EmbeddedResource>` assembly manifest streams indexed by a generated `FrozenDictionary<string, EmbeddedAssetInfo>`, and served directly from memory over the OS WebView custom scheme (`cails://app/` on macOS/Linux, and WebView2's `https://cails.localhost/` virtual origin mapped to `cails://app` on Windows).

## Top-Frame-Only Bridge Isolation (`<iframe>` Protection)

The native IPC bridge is strictly isolated to the top-level main frame so untrusted, cross-origin, or sandboxed `<iframe>` subframes cannot access or forge `[CailsService]` RPCs:

- **Linux (`WebKit2GTK 4.1`)**: The bootstrap transport is injected with `WEBKIT_USER_CONTENT_INJECT_TOP_FRAME` and guarded to trusted `cails:` / loopback origins, sealing a per-WebView 128-bit cryptographic capability token inside a frozen `window.__cails_transport` closure verified in constant time in native C before forwarding frames.
- **macOS (`WKWebView`)**: Script message handlers validate `frameInfo.isMainFrame` and inspect `WKSecurityOrigin` directly from Objective-C, and navigation policy delegates intercept `targetFrame == nil` (`target="_blank"` / `window.open`) popups.
- **Windows (`WebView2`)**: Native COM handlers wire `NavigationStarting`, `FrameNavigationStarting`, `NewWindowRequested`, and `WebMessageReceived`, inspecting message source origins strictly against the allowed origin set and preventing unmanaged popup windows.
- **Origin-gated DocumentStart bootstrap & fail-closed origins**: `@cails/runtime` only installs `window.__cails` when executing in the top frame (`window === window.top`) on an origin matching `CailsSecurityOptions.AllowedMessageOrigins`. Messages from non-main frames, opaque `null` origins, or missing/`about:blank` origins fail closed and are rejected before deserialization.

## Origin Validation, Navigation Allowlists, and Dev-Server Gating

Every inbound bridge message and top-level WebView navigation is inspected by `IBridgeSecurityGuard` and `INavigationPolicy`:

- Only `cails://app` (plus an explicit loopback `CAILS_DEV_URL` during `cails dev`) may invoke `[CailsService]` RPCs.
- `CAILS_DEV_URL` and `--DEV_URL` are gated by `CailsAppOptions.AllowDevServerOverride` — enabled by default **only** when the entry assembly is a `Debug` build and disabled in `Release` builds — and strictly restricted by `DevOverridePolicy.IsLoopbackHttpUri` to credential-free loopback HTTP/HTTPS origins (`localhost`, `127.0.0.1`, `[::1]`).
- Untrusted external URLs (`https://...`) are blocked from navigating the app WebView unless explicitly allowlisted in `CailsSecurityOptions.AllowedNavigationOrigins`. `ExternalNavigationHandler` is only invoked for top-level main-frame navigations so subframes cannot trigger OS browser popups.
- Unhandled C# exceptions are scrubbed to opaque `CailsError` frames in production unless `IncludeExceptionDetails = true` is explicitly enabled for development.

## Asset Pipeline, Symlink Containment, File Drops, and Wire Hardening

- **Canonical symlink containment:** `PhysicalDirectoryAssetProvider` resolves symbolic links and directory junctions on the root, intermediate directories, and target file, denying any asset whose real path escapes the configured asset root.
- **Bounded Brotli decoding & fast-path HTTP semantics:** `BrotliAssetDecoder` enforces a configurable `MaxDecompressedAssetBytes` cap (64 MiB default), returning HTTP `413 Payload Too Large` on decompression bombs. `AssetPipeline` evaluates `If-None-Match` (`304 Not Modified`) and non-Range `HEAD` requests before decompressing Brotli payloads.
- **Strict wire validation:** Both C# and TypeScript codecs reject non-`0x00` gRPC frame flags, invalid UTF-8 byte sequences, frames exceeding 16 MiB, and Protobuf nesting deeper than 64 levels.
- **Local-only file drops:** `FileDropUriParser` rejects remote UNC / non-`localhost` `file://` hosts and raw `//` or `\\` network paths while preserving `file:///...` and `file://localhost/...`.
- **Scaffolded CSP `<meta>` tags:** All six frontend templates ship with a baseline `<meta http-equiv="Content-Security-Policy">` tag alongside `AssetPipeline`'s automatic CSP response header for HTML/XHTML/SVG assets.
- **Conditional Linux DMABUF fallback:** `LinuxGpuCompatibility` only disables `WEBKIT_DISABLE_DMABUF_RENDERER` in containers, CI, WSL, virtual X servers (`Xvfb`/`Xephyr`/`Xnest`/`Xvnc`), software-GL, missing `/dev/dri/renderD*`, or hypervisor VMs — keeping GPU acceleration enabled on bare-metal Linux desktops.

## Manifest Path Containment and Safe Binding Pruning

- `ManifestValidator` canonicalizes `backend.project`, `frontend.dir`, `frontend.distDir`, and `frontend.bindingsOutDir` in `cails.json` and rejects paths that escape the project root or set `bindingsOutDir` equal to `frontend.dir`.
- `TypeScriptAtomicWriter` only prunes stale `.ts` and `.proto` files inside `bindingsOutDir` that begin with the `// <auto-generated` header, preventing accidental deletion of hand-written source files.

## Configuring Security Policies and Blob Capabilities

Large binary payloads bypass bridge serialization using `IBlobStore`, which mounts short-lived, 128-bit unguessable capability tokens at `cails://app/__blob/{token}` with bounded memory budgets.

```csharp compile-check
using Cails.Assets.Blobs.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Mock.Hosting;

namespace SecurityGuideSample;

public static class SecurityConfiguration
{
    public static CailsApp BuildHardenedHost()
    {
        var builder = CailsApp.CreateBuilder();
        builder.Options.ApplicationName = "HardenedApp";
        builder.Options.ApplicationId = "com.example.hardened";
        builder.UsePlatform(new MockPlatformHost());

        builder.Services.AddCailsBridge(
            configureSecurity: security =>
            {
                security.EnableDevTools = false;
                security.IncludeExceptionDetails = false;
                security.AllowedNavigationOrigins.Add("cails://app");
            },
            configureAssets: assets =>
            {
                assets.EnableSpaFallback = true;
            },
            configureBlobs: blobs =>
            {
                blobs.MaxTotalBytes = 64 * 1024 * 1024;
                blobs.DefaultTtl = TimeSpan.FromMinutes(2);
            });

        return builder.Build();
    }
}
```

## Code Signing Credential Redaction

When running `cails package --sign` or `cails package --dry-run-sign`, `SigningHookRunner` reads signing secrets strictly from environment variables (`CAILS_WINDOWS_SIGN_PASSWORD`, `CAILS_NOTARY_PASSWORD`) and replaces every secret occurrence with `[REDACTED]` in stdout, stderr, and audit logs.

## Related Guides

- [Quickstart Guide](./quickstart.md)
- [Bridge & Roslyn Codegen Guide](./bridge-and-codegen.md)
- [Wails to Cails Migration Guide](./wails-to-cails-migration.md)
