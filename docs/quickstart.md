# Cails Quickstart Guide

Build fast, single-binary native desktop apps in **C# 14 / .NET 10** using OS-native WebViews (`WebView2`, `WKWebView`, `WebKit2GTK 4.1`), zero open network ports, and compile-time Brotli asset embedding.

## Prerequisites

- **.NET 10 SDK** (`10.0+`)
- **Frontend runtime**: `bun`, `pnpm`, or `npm`
- **OS Native WebView Toolchain**:
  - **Windows**: WebView2 Runtime (pre-installed on Windows 10/11) + Visual Studio C++ Build Tools (for NativeAOT)
  - **macOS**: Xcode Command Line Tools (`WKWebView` built-in)
  - **Linux**: `libwebkit2gtk-4.1-dev`, `clang`, `zlib1g-dev`

## Install the Cails CLI

```bash
dotnet tool install -g Cails.Cli
cails doctor
```

## Scaffold and Run a New App

Cails ships templates for React 19 (`react-ts`), Vue 3 (`vue-ts`), Angular v22 (`angular-ts`), Svelte 5 (`svelte-ts`), SolidJS (`solid-ts`), and Vanilla TS (`vanilla-ts`).

```bash
cails init MyDesktopApp -t react-ts --pm bun
cd MyDesktopApp
cails dev
```

## Minimal Host Wiring

Add the all-in-one `Cails` NuGet metapackage (`<PackageReference Include="Cails" Version="0.3.0" />`) to wire `Cails.Core`, `Cails.Assets`, platform backends, `Cails.Generators`, and `Cails.Sdk` MSBuild asset embedding in one reference.

In desktop applications, call `builder.UseDefaultPlatform()` from `Cails.Hosting` to bind the native OS WebView host (`WindowsPlatformHost`, `MacOSPlatformHost`, or `LinuxPlatformHost`) automatically, and create windows inside `app.OnReady(...)` once the native platform event loop is initialized:

```csharp compile-check
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;

namespace QuickstartDesktopSample;

public static class DesktopBootstrap
{
    public static async Task RunDesktopAsync(string[] args)
    {
        var builder = CailsApp.CreateBuilder(args);
        builder.Options.ApplicationName = "MyDesktopApp";
        builder.Options.ApplicationId = "com.example.mydesktopapp";
        builder.UseDefaultPlatform();
        builder.Services.AddCailsBridge();

        await using var app = builder.Build();
        app.OnReady(async ct =>
        {
            await app.Windows.CreateMainAsync(
                new WindowOptions("MyDesktopApp", Width: 1120, Height: 760, InitialUri: builder.Options.ResolveInitialUri()),
                ct: ct).ConfigureAwait(false);
        });
        await app.RunAsync().ConfigureAwait(false);
    }
}
```

For headless unit and integration tests without an OS display server, plug in `MockPlatformHost` directly:

```csharp compile-check
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;

namespace QuickstartSample;

public static class QuickstartHost
{
    public static CailsApp BuildSampleHost(string[] args)
    {
        var builder = CailsApp.CreateBuilder(args);
        builder.Options.ApplicationName = "MyDesktopApp";
        builder.Options.ApplicationId = "com.example.mydesktopapp";
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge();
        return builder.Build();
    }

    public static WindowOptions CreateMainWindowOptions()
        => new("MyDesktopApp", Width: 1120, Height: 760, InitialUri: new Uri("cails://app/"));
}
```

## Single-Binary Build and Packaging

Compile a stripped NativeAOT binary with embedded Brotli frontend assets (`embed.FS` parity), or fall back to self-contained `SingleFile`:

```bash
cails build                     # NativeAOT single binary (<= 18 MB)
cails build --no-aot            # Profile A: PublishSingleFile + PublishTrimmed
cails package --format deb      # Linux .deb (.AppDir via --format appimage)
cails package --format dmg      # macOS .app / .dmg
cails package --format nsis     # Windows DPI manifest + NSIS installer script
```

## Showcase Reference Apps

Explore the two end-to-end showcase applications included in this repository:

- [MarkdownNotes](../samples/MarkdownNotes/Program.cs) — Multi-window Markdown editor using `IWindowManager`, `IDialogService`, `ITrayService`, and `IMediator`.
- [SystemMonitor](../samples/SystemMonitor/Program.cs) — Live telemetry monitor streaming `IAsyncEnumerable<T>` frames over binary gRPC into a `<canvas>` chart.

## Next Steps

- [Bridge & Roslyn Codegen Guide](./bridge-and-codegen.md)
- [Security Model](./security-model.md)
- [Wails to Cails Migration Guide](./wails-to-cails-migration.md)
