using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Windowing;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Abstractions.Windowing;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Desktop;

/// <summary>
/// Built-in reflection-free <see cref="IServiceInvokerRegistrar"/> exposing binary Protobuf gRPC endpoints
/// <c>/__cails.window/*</c>, <c>/__cails.dialog/*</c>, <c>/__cails.clipboard/*</c>, and <c>/__cails.screen/*</c>.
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
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "SetTitle", async (req, ctx) =>
        {
            var title = DesktopProtoCodecs.DecodeString(req.Span);
            await WithWindowAsync(ctx, w => w.SetTitle(title)).ConfigureAwait(false);
            return ReadOnlyMemory<byte>.Empty;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Minimize", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Minimized)).ConfigureAwait(false); return ReadOnlyMemory<byte>.Empty; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Maximize", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Maximized)).ConfigureAwait(false); return ReadOnlyMemory<byte>.Empty; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Restore", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Normal)).ConfigureAwait(false); return ReadOnlyMemory<byte>.Empty; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Fullscreen", async (_, ctx) => { await WithWindowAsync(ctx, w => w.SetState(WindowState.Fullscreen)).ConfigureAwait(false); return ReadOnlyMemory<byte>.Empty; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Center", async (_, ctx) => { await WithWindowAsync(ctx, w => w.Center()).ConfigureAwait(false); return ReadOnlyMemory<byte>.Empty; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "Close", async (_, ctx) => { await WithWindowAsync(ctx, w => w.Close()).ConfigureAwait(false); return ReadOnlyMemory<byte>.Empty; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "StartDrag", async (_, ctx) => { await WithWindowAsync(ctx, w => w.StartDragMove()).ConfigureAwait(false); return ReadOnlyMemory<byte>.Empty; }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "SetAlwaysOnTop", async (req, ctx) =>
        {
            var onTop = DesktopProtoCodecs.DecodeBool(req.Span);
            await WithWindowAsync(ctx, w => w.SetAlwaysOnTop(onTop)).ConfigureAwait(false);
            return ReadOnlyMemory<byte>.Empty;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.window", "SetBounds", async (req, ctx) =>
        {
            var bounds = DesktopProtoCodecs.DecodeBounds(req.Span);
            await WithWindowAsync(ctx, w => w.SetBounds(bounds)).ConfigureAwait(false);
            return ReadOnlyMemory<byte>.Empty;
        }));
    }

    private void RegisterDialogMethods(IServiceInvokerRegistry registry)
    {
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.dialog", "OpenFile", async (req, ctx) =>
        {
            var opts = DesktopDialogProtoCodecs.DecodeOpenFileOptions(req.Span);
            _windows.TryGet(ctx.WindowId, out var owner);
            var paths = await _platform.Dialogs.OpenFileAsync(opts, owner, ctx.CancellationToken).ConfigureAwait(false);
            return DesktopProtoCodecs.EncodeStringList(paths);
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.dialog", "SaveFile", async (req, ctx) =>
        {
            var opts = DesktopDialogProtoCodecs.DecodeSaveFileOptions(req.Span);
            _windows.TryGet(ctx.WindowId, out var owner);
            var path = await _platform.Dialogs.SaveFileAsync(opts, owner, ctx.CancellationToken).ConfigureAwait(false);
            return DesktopProtoCodecs.EncodeNullableString(path);
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.dialog", "Message", async (req, ctx) =>
        {
            var opts = DesktopDialogProtoCodecs.DecodeMessageOptions(req.Span);
            _windows.TryGet(ctx.WindowId, out var owner);
            var confirmed = await _platform.Dialogs.ShowMessageAsync(opts, owner, ctx.CancellationToken).ConfigureAwait(false);
            return DesktopProtoCodecs.EncodeBool(confirmed);
        }));
    }

    private void RegisterClipboardAndScreenMethods(IServiceInvokerRegistry registry)
    {
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.clipboard", "GetText", async (_, ctx) =>
        {
            var text = await _platform.Clipboard.GetTextAsync(ctx.CancellationToken).ConfigureAwait(false);
            return DesktopProtoCodecs.EncodeNullableString(text);
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.clipboard", "SetText", async (req, ctx) =>
        {
            await _platform.Clipboard.SetTextAsync(DesktopProtoCodecs.DecodeString(req.Span), ctx.CancellationToken).ConfigureAwait(false);
            return ReadOnlyMemory<byte>.Empty;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.clipboard", "Clear", async (_, ctx) =>
        {
            await _platform.Clipboard.ClearAsync(ctx.CancellationToken).ConfigureAwait(false);
            return ReadOnlyMemory<byte>.Empty;
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.screen", "GetAll", (_, _) =>
        {
            var w = new ProtoWriter(128);
            foreach (var screen in _platform.Screens.GetAll()) { w.WriteSubMessage(1, sub => DesktopProtoCodecs.WriteScreen(sub, screen)); }
            return ValueTask.FromResult(w.WrittenMemory);
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.screen", "GetPrimary", (_, _) =>
        {
            var w = new ProtoWriter(64);
            DesktopProtoCodecs.WriteScreen(w, _platform.Screens.GetPrimary());
            return ValueTask.FromResult(w.WrittenMemory);
        }));
        registry.Register(DelegateServiceMethodInvoker.CreateUnary("__cails.screen", "GetTheme", (_, _) =>
            ValueTask.FromResult<ReadOnlyMemory<byte>>(DesktopProtoCodecs.EncodeString(_platform.SystemTheme == WindowTheme.Dark ? "dark" : "light"))));
    }

    private ValueTask WithWindowAsync(CallContext ctx, Action<IWindowHandle> action)
        => _windows.TryGet(ctx.WindowId, out var win) && win is not null
            ? _platform.Dispatcher.InvokeAsync(() => action(win), ctx.CancellationToken)
            : ValueTask.CompletedTask;
}
