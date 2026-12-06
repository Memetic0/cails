using System.Text.Json;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Desktop.Serialization;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Desktop;

/// <summary>
/// Built-in reflection-free <see cref="IServiceInvokerRegistrar"/> exposing <c>__cails.window</c>,
/// <c>__cails.dialog</c>, <c>__cails.clipboard</c>, and <c>__cails.screen</c> to <c>@cails/runtime</c>.
/// </summary>
public sealed class CailsDesktopRpcRegistrar : IServiceInvokerRegistrar
{
    private readonly IPlatformHost _platform;
    private readonly IWindowManager _windows;

    /// <summary>Initializes a new instance of the <see cref="CailsDesktopRpcRegistrar"/> class.</summary>
    public CailsDesktopRpcRegistrar(IPlatformHost platform, IWindowManager windows)
    {
        _platform = platform ?? throw new ArgumentNullException(nameof(platform));
        _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    }

    /// <inheritdoc />
    public void Register(IServiceInvokerRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        RegisterWindowMethods(registry);
        RegisterDialogMethods(registry);
        RegisterClipboardAndScreenMethods(registry);
    }

    private void RegisterWindowMethods(IServiceInvokerRegistry registry)
    {
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "SetTitle", async (args, ctx) =>
        {
            var title = args.GetArrayLength() > 0 ? args[0].GetString() ?? string.Empty : string.Empty;
            await WithWindowAsync(ctx, w => w.SetTitle(title)).ConfigureAwait(false);
            return default;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Minimize", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Minimized)).ConfigureAwait(false); return default; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Maximize", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Maximized)).ConfigureAwait(false); return default; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Restore", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Normal)).ConfigureAwait(false); return default; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Fullscreen", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Fullscreen)).ConfigureAwait(false); return default; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Center", async (_, ctx) => { await WithWindowAsync(ctx, w => w.Center()).ConfigureAwait(false); return default; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Close", async (_, ctx) => { await WithWindowAsync(ctx, w => w.Close()).ConfigureAwait(false); return default; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "StartDrag", async (_, ctx) => { await WithWindowAsync(ctx, w => w.StartDragMove()).ConfigureAwait(false); return default; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "SetAlwaysOnTop", async (args, ctx) =>
        {
            var onTop = args.GetArrayLength() > 0 && args[0].GetBoolean();
            await WithWindowAsync(ctx, w => w.SetAlwaysOnTop(onTop)).ConfigureAwait(false);
            return default;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "SetBounds", async (args, ctx) =>
        {
            var bounds = JsonSerializer.Deserialize(args[0], CailsDesktopJsonContext.Default.WindowBounds);
            await WithWindowAsync(ctx, w => w.SetBounds(bounds)).ConfigureAwait(false);
            return default;
        }));
    }

    private void RegisterDialogMethods(IServiceInvokerRegistry registry)
    {
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.dialog", "OpenFile", async (args, ctx) =>
        {
            var opts = args.GetArrayLength() > 0 && args[0].ValueKind == JsonValueKind.Object
                ? JsonSerializer.Deserialize(args[0], CailsDesktopJsonContext.Default.OpenFileDialogOptions) ?? new OpenFileDialogOptions()
                : new OpenFileDialogOptions();
            _windows.TryGet(ctx.WindowId, out var owner);
            var paths = await _platform.Dialogs.OpenFileAsync(opts, owner, ctx.CancellationToken).ConfigureAwait(false);
            return JsonSerializer.SerializeToElement(paths, CailsDesktopJsonContext.Default.IReadOnlyListString);
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.dialog", "SaveFile", async (args, ctx) =>
        {
            var opts = args.GetArrayLength() > 0 && args[0].ValueKind == JsonValueKind.Object
                ? JsonSerializer.Deserialize(args[0], CailsDesktopJsonContext.Default.SaveFileDialogOptions) ?? new SaveFileDialogOptions()
                : new SaveFileDialogOptions();
            _windows.TryGet(ctx.WindowId, out var owner);
            var path = await _platform.Dialogs.SaveFileAsync(opts, owner, ctx.CancellationToken).ConfigureAwait(false);
            return path is null ? default : JsonSerializer.SerializeToElement(path, CailsDesktopJsonContext.Default.String);
        }));

        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.dialog", "Message", async (args, ctx) =>
        {
            var opts = JsonSerializer.Deserialize(args[0], CailsDesktopJsonContext.Default.MessageDialogOptions)
                ?? new MessageDialogOptions("Cails", string.Empty);
            _windows.TryGet(ctx.WindowId, out var owner);
            var confirmed = await _platform.Dialogs.ShowMessageAsync(opts, owner, ctx.CancellationToken).ConfigureAwait(false);
            return JsonSerializer.SerializeToElement(confirmed, CailsDesktopJsonContext.Default.Boolean);
        }));
    }

    private void RegisterClipboardAndScreenMethods(IServiceInvokerRegistry registry)
    {
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.clipboard", "GetText", async (_, ctx) =>
        {
            var text = await _platform.Clipboard.GetTextAsync(ctx.CancellationToken).ConfigureAwait(false);
            return text is null ? default : JsonSerializer.SerializeToElement(text, CailsDesktopJsonContext.Default.String);
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.clipboard", "SetText", async (args, ctx) =>
        {
            var text = args.GetArrayLength() > 0 ? args[0].GetString() ?? string.Empty : string.Empty;
            await _platform.Clipboard.SetTextAsync(text, ctx.CancellationToken).ConfigureAwait(false);
            return default;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.clipboard", "Clear", async (_, ctx) =>
        {
            await _platform.Clipboard.ClearAsync(ctx.CancellationToken).ConfigureAwait(false);
            return default;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.screen", "GetAll", (_, _) =>
            ValueTask.FromResult(JsonSerializer.SerializeToElement(_platform.Screens.GetAll(), CailsDesktopJsonContext.Default.IReadOnlyListScreenInfo))));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.screen", "GetPrimary", (_, _) =>
            ValueTask.FromResult(JsonSerializer.SerializeToElement(_platform.Screens.GetPrimary(), CailsDesktopJsonContext.Default.ScreenInfo))));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.screen", "GetTheme", (_, _) =>
            ValueTask.FromResult(JsonSerializer.SerializeToElement(_platform.SystemTheme == WindowTheme.Dark ? "dark" : "light", CailsDesktopJsonContext.Default.String))));
    }

    private ValueTask WithWindowAsync(CallContext ctx, Action<IWindowHandle> action)
        => _windows.TryGet(ctx.WindowId, out var win) && win is not null
            ? _platform.Dispatcher.InvokeAsync(() => action(win), ctx.CancellationToken)
            : ValueTask.CompletedTask;
}
