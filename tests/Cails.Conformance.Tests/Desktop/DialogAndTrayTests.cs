using System.Buffers.Binary;
using Cails.Conformance.Tests.Harness;
using Cails.Core.Hosting;
using Cails.Core.Lifecycle.Types;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Tray.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Linux.Services;
using Cails.Platform.MacOS.Dialogs;
using Cails.Platform.MacOS.Services;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Windows.Dialogs;
using Cails.Platform.Windows.Services;
using Cails.Platform.Windows.Tray;
using Xunit;

namespace Cails.Conformance.Tests.Desktop;

[Collection("LinuxGtk")]
public sealed class DialogAndTrayTests
{
    private static byte[] CreateMinimalPngHeader(int width, int height)
    {
        var bytes = new byte[32];
        byte[] sig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        sig.CopyTo(bytes, 0);
        bytes[12] = (byte)'I';
        bytes[13] = (byte)'H';
        bytes[14] = (byte)'D';
        bytes[15] = (byte)'R';
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20, 4), height);
        return bytes;
    }

    [Fact]
    public void DialogMappersAcrossWindowsMacOSAndLinuxProduceAccurateNativeSpecs()
    {
        var openOpts = new OpenFileDialogOptions(
            Title: "Pick Images",
            DefaultDirectory: "/tmp",
            AllowMultiple: true,
            SelectDirectories: false,
            Filters:
            [
                new FileDialogFilter("Images", ["png", "*.jpg"]),
                new FileDialogFilter("Text", [".txt"]),
            ]);

        var openFlags = WindowsDialogSpecMapper.ToOpenDialogFlags(openOpts);
        Assert.True((openFlags & WindowsDialogSpecMapper.FosAllowMultiSelect) != 0);
        Assert.True((openFlags & WindowsDialogSpecMapper.FosFileMustExist) != 0);
        Assert.True((openFlags & WindowsDialogSpecMapper.FosPickFolders) == 0);

        var folderFlags = WindowsDialogSpecMapper.ToOpenDialogFlags(openOpts with { SelectDirectories = true });
        Assert.True((folderFlags & WindowsDialogSpecMapper.FosPickFolders) != 0);

        var winSpecs = WindowsDialogSpecMapper.ToFilterSpecs(openOpts.Filters);
        Assert.Equal(2, winSpecs.Count);
        Assert.Equal("*.png;*.jpg", winSpecs[0].PatternSpec);
        Assert.Equal("*.txt", winSpecs[1].PatternSpec);

        var msgFlags = WindowsDialogSpecMapper.ToMessageBoxFlags(
            new MessageDialogOptions("Confirm", "Continue?", MessageDialogKind.Warning, MessageDialogButtons.YesNo));
        Assert.Equal(0x00000034u, msgFlags);

        var macExts = MacOSDialogFilterMapper.ExtractNormalizedExtensions(openOpts.Filters);
        Assert.Equal(["png", "jpg", "txt"], macExts);
        Assert.Equal("png,jpg,txt", MacOSDialogFilterMapper.ToExtensionsCsv(openOpts.Filters));
        Assert.Null(MacOSDialogFilterMapper.ToExtensionsCsv([new FileDialogFilter("All", ["*.*"])]));

        var (linuxNames, linuxPatterns) = LinuxDialogService.FormatFilters(openOpts.Filters);
        Assert.Equal("Images\nText", linuxNames);
        Assert.Equal("*.png;*.jpg\n*.txt", linuxPatterns);
    }

    [Fact]
    public void WindowsPngIconBuilderAndWindowsMacOSTrayServicesManageLifecycleCleanly()
    {
        var png = CreateMinimalPngHeader(32, 32);
        Assert.True(WindowsPngIconBuilder.IsValidPng(png));
        Assert.True(WindowsPngIconBuilder.TryReadPngDimensions(png, out var w, out var h));
        Assert.Equal(32, w);
        Assert.Equal(32, h);
        Assert.Equal(16, WindowsPngIconBuilder.GetScaledTrayIconPixels(96));
        Assert.Equal(24, WindowsPngIconBuilder.GetScaledTrayIconPixels(144));
        Assert.Equal(32, WindowsPngIconBuilder.GetScaledTrayIconPixels(192));

        var ico = WindowsPngIconBuilder.WrapPngAsIco(png);
        Assert.Equal(22 + png.Length, ico.Length);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(2, 2)));

        var winTray = new WindowsTrayService();
        Assert.False(winTray.HasActiveIcon);
        var winHandle = (WindowsTrayHandle)winTray.Create(new TrayOptions("WinApp", png));
        Assert.True(winTray.HasActiveIcon);
        winHandle.SetTooltip("WinApp Updated");
        Assert.Equal("WinApp Updated", winHandle.Tooltip);
        winHandle.SetMenu(MenuBuilder.Create().Item("Open", () => { }, id: "open").Build());
        Assert.NotNull(winHandle.CurrentMenu);
        winHandle.Dispose();
        Assert.True(winHandle.IsDisposed);
        Assert.False(winTray.HasActiveIcon);

        var macTray = new MacOSTrayService();
        var macHandle = (MacOSTrayHandle)macTray.Create(new TrayOptions("MacApp", png, IsTemplateImage: true));
        Assert.True(macTray.HasActiveIcon);
        Assert.True(macHandle.IsTemplateImage);
        macHandle.SetTooltip("MacApp Updated");
        Assert.Equal("MacApp Updated", macHandle.Tooltip);
        macHandle.Dispose();
        Assert.True(macHandle.IsDisposed);
        Assert.False(macTray.HasActiveIcon);
    }

    [Fact]
    public async Task WindowlessKeepAliveTrayModeKeepsAppAliveWhenAllWindowsClose()
    {
        var platform = new MockPlatformHost();
        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(platform);
        await using var app = builder.Build();

        var stayedRunningAfterClose = false;
        app.OnReady(async ct =>
        {
            var tray = app.Tray.Create(new TrayOptions("Background Agent", CreateMinimalPngHeader(16, 16)));
            var win = await app.Windows.CreateMainAsync(new WindowOptions("Main"), "main", ct).ConfigureAwait(false);
            await app.Dispatcher.InvokeAsync(win.Close, ct).ConfigureAwait(false);

            // Give any unintended auto-quit callback a chance to fire while tray is still active.
            await Task.Delay(50, ct).ConfigureAwait(false);
            stayedRunningAfterClose = app.Tray.HasActiveIcon && app.Windows.All.Count == 0 && app.State is CailsAppState.Ready or CailsAppState.Running;

            tray.Dispose();
            Assert.False(app.Tray.HasActiveIcon);
            app.Quit(0);
        });

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var exitCode = await app.RunAsync(cts.Token);
        Assert.Equal(0, exitCode);
        Assert.True(stayedRunningAfterClose);
    }

    [Fact]
    public void LinuxTrayServiceFallsBackGracefullyWhenNoStatusNotifierWatcherExists()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var trayService = new LinuxTrayService();
        Assert.False(trayService.HasActiveIcon);

        var handle = (LinuxTrayHandle)trayService.Create(new TrayOptions("NoWatcherApp", CreateMinimalPngHeader(16, 16)));
        try
        {
            Assert.True(trayService.HasActiveIcon);
            Assert.False(handle.IsRegisteredWithWatcher);
            handle.SetTooltip("Updated Without Watcher");
            Assert.Equal("Updated Without Watcher", handle.Tooltip);
        }
        finally
        {
            handle.Dispose();
        }

        Assert.False(trayService.HasActiveIcon);
    }
}
