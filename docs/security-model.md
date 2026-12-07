# Cails Security Model

Cails is designed from the ground up for **zero-network local execution**, strict origin isolation, capability-scoped binary transfers, and redacted build/signing pipelines.

## Zero Open Network Ports

In production builds, Cails opens **zero TCP or UDP listening sockets**. Frontend HTML, JS, CSS, and binary assets are served directly from compiled `.rodata` Brotli spans via the OS WebView custom URI scheme (`cails://app/`).

## Origin Validation and Navigation Allowlists

Every inbound bridge message and top-level WebView navigation is inspected by `IBridgeSecurityGuard` and `INavigationPolicy`:

- Only `cails://app` (plus explicit `CAILS_DEV_URL` during `cails dev`) may invoke `[CailsService]` RPCs.
- Untrusted external URLs (`https://...`) are blocked from navigating the app WebView unless explicitly allowlisted in `CailsSecurityOptions.AllowedNavigationOrigins`.
- Unhandled C# exceptions are scrubbed to opaque `CailsError` frames in production unless `IncludeExceptionDetails = true` is explicitly enabled for development.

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
