using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Linux.Menus;
using Cails.Platform.MacOS.Menus;
using Cails.Platform.MacOS.Services;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Windows.Menus;
using Cails.Platform.Windows.Services;
using Xunit;

namespace Cails.Conformance.Tests.Desktop;

public sealed class MenuAndAcceleratorTests
{
    [Fact]
    public void AcceleratorParserMapsCmdOrCtrlPerOperatingSystemAndFormatsNativeTargets()
    {
        var macSave = AcceleratorParser.Parse("CmdOrCtrl+S", isMacOS: true);
        Assert.Equal(AcceleratorModifiers.Meta, macSave.Modifiers);
        Assert.Equal("S", macSave.Key);
        Assert.Equal("Cmd+S", macSave.PlatformDisplayString);

        var winSave = AcceleratorParser.Parse("CmdOrCtrl+S", isMacOS: false);
        Assert.Equal(AcceleratorModifiers.Ctrl, winSave.Modifiers);
        Assert.Equal("S", winSave.Key);
        Assert.Equal("Ctrl+S", winSave.PlatformDisplayString);
        Assert.Equal("<Control>s", LinuxAcceleratorFormatter.ToAcceleratorString(winSave));
        Assert.Equal((ushort)'S', WindowsVirtualKeyMapper.ToVirtualKey(winSave.Key));

        var palette = AcceleratorParser.Parse("CmdOrCtrl+Shift+P", isMacOS: false);
        Assert.Equal(AcceleratorModifiers.Ctrl | AcceleratorModifiers.Shift, palette.Modifiers);
        Assert.Equal("<Control><Shift>p", LinuxAcceleratorFormatter.ToAcceleratorString(palette));
        Assert.Equal((ushort)'P', WindowsVirtualKeyMapper.ToVirtualKey(palette.Key));

        var f11 = AcceleratorParser.Parse("Alt+F11", isMacOS: false);
        Assert.Equal((ushort)0x7A, WindowsVirtualKeyMapper.ToVirtualKey(f11.Key));

        var enter = AcceleratorParser.Parse("Ctrl+Enter", isMacOS: false);
        Assert.Equal("<Control>Return", LinuxAcceleratorFormatter.ToAcceleratorString(enter));
        Assert.Equal((ushort)0x0D, WindowsVirtualKeyMapper.ToVirtualKey(enter.Key));

        Assert.False(AcceleratorParser.TryParse("", isMacOS: false, out _));
        Assert.False(AcceleratorParser.TryParse("BogusMod+K", isMacOS: false, out _));
        Assert.Throws<FormatException>(() => AcceleratorParser.Parse("BadMod+X", isMacOS: false));
    }

    [Fact]
    public void MenuBuilderConstructsNestedItemsCheckboxesRadiosSeparatorsAndRoles()
    {
        var clicks = 0;
        var selectedMode = string.Empty;
        var menu = MenuBuilder.Create()
            .Submenu("File", sub => sub
                .Item("Save", "CmdOrCtrl+S", () => clicks++, id: "file.save")
                .Separator()
                .Checkbox("Auto Save", true, _ => { }, id: "file.autosave")
                .RadioGroup("mode", [("file.mode.a", "Mode A"), ("file.mode.b", "Mode B")], "file.mode.a", id => selectedMode = id)
                .Quit(), id: "file")
            .Submenu("Edit", sub => sub
                .Undo()
                .Redo()
                .Separator()
                .Cut()
                .Copy()
                .Paste()
                .SelectAll(), id: "edit")
            .Build();

        Assert.Equal(2, menu.Items.Count);
        var fileSub = menu.Items[0].Submenu!;
        Assert.Equal(6, fileSub.Count);
        Assert.Equal(MenuItemKind.Action, fileSub[0].Kind);
        Assert.Equal("CmdOrCtrl+S", fileSub[0].Accelerator);
        Assert.Equal(MenuItemKind.Separator, fileSub[1].Kind);
        Assert.Equal(MenuItemKind.Checkbox, fileSub[2].Kind);
        Assert.True(fileSub[2].Checked);
        Assert.Equal(MenuItemKind.Radio, fileSub[3].Kind);
        Assert.True(fileSub[3].Checked);
        Assert.False(fileSub[4].Checked);
        Assert.Equal(MenuItemKind.Role, fileSub[5].Kind);
        Assert.Equal("Quit", fileSub[5].Role);

        fileSub[0].OnClick!.Invoke();
        fileSub[4].OnClick!.Invoke();
        Assert.Equal(1, clicks);
        Assert.Equal("file.mode.b", selectedMode);
    }

    [Fact]
    public async Task MockMenuServiceTracksDynamicEnabledCheckedAndInvocation()
    {
        await using var host = new MockPlatformHost();
        var invoked = 0;
        var menu = MenuBuilder.Create()
            .Item("Run", "CmdOrCtrl+R", () => invoked++, id: "act.run")
            .Checkbox("Flag", false, _ => { }, id: "act.flag")
            .Build();

        await host.Dispatcher.InvokeAsync(() =>
        {
            host.Menus.SetApplicationMenu(menu);
            Assert.True(host.Menus.TryInvokeItem("act.run"));
            Assert.Equal(1, invoked);

            host.Menus.SetItemEnabled("act.run", false);
            Assert.False(host.MockMenus.IsItemEnabled("act.run"));
            Assert.False(host.Menus.TryInvokeItem("act.run"));
            Assert.Equal(1, invoked);

            host.Menus.SetItemChecked("act.flag", true);
            Assert.True(host.MockMenus.IsItemChecked("act.flag"));
        });
    }

    [Fact]
    public void WindowsMenuServiceDispatchesCommandIdsAndAcceleratorsAndRespectsEnabledState()
    {
        var saved = 0;
        var menu = MenuBuilder.Create()
            .Submenu("File", sub => sub
                .Item("Save", "CmdOrCtrl+S", () => saved++, id: "file.save")
                .Checkbox("Word Wrap", false, _ => { }, id: "file.wrap"), id: "file")
            .Build();

        var service = new WindowsMenuService();
        service.SetApplicationMenu(menu);

        Assert.True(service.CommandTable.TryGetCommandId("file.save", out var cmdId));
        Assert.True(service.CommandTable.TryDispatchCommandId(cmdId));
        Assert.Equal(1, saved);

        Assert.True(service.CommandTable.TryDispatchAccelerator(AcceleratorModifiers.Ctrl, (ushort)'S'));
        Assert.Equal(2, saved);

        service.SetItemEnabled("file.save", false);
        Assert.False(service.CommandTable.IsEnabled("file.save"));
        Assert.False(service.TryInvokeItem("file.save"));
        Assert.False(service.CommandTable.TryDispatchAccelerator(AcceleratorModifiers.Ctrl, (ushort)'S'));
        Assert.Equal(2, saved);

        service.SetItemChecked("file.wrap", true);
        Assert.True(service.CommandTable.IsChecked("file.wrap"));
    }

    [Fact]
    public void MacOSMenuServiceWiresStandardEditResponderSelectorsAndCustomActions()
    {
        var customClicks = 0;
        var menu = MenuBuilder.Create()
            .Submenu("App", sub => sub
                .Item("Custom Action", "CmdOrCtrl+K", () => customClicks++, id: "app.custom")
                .Checkbox("Option", false, _ => { }, id: "app.opt")
                .Quit(), id: "app")
            .Submenu("Edit", sub => sub
                .Undo()
                .Redo()
                .Cut()
                .Copy()
                .Paste()
                .SelectAll(), id: "edit")
            .Build();

        Assert.True(MacOSRoleSelectorMapper.HasStandardEditRoles(menu));

        var service = new MacOSMenuService();
        service.SetApplicationMenu(menu);

        Assert.Equal("undo:", service.GetBoundSelector("role:Undo"));
        Assert.Equal("redo:", service.GetBoundSelector("role:Redo"));
        Assert.Equal("cut:", service.GetBoundSelector("role:Cut"));
        Assert.Equal("copy:", service.GetBoundSelector("role:Copy"));
        Assert.Equal("paste:", service.GetBoundSelector("role:Paste"));
        Assert.Equal("selectAll:", service.GetBoundSelector("role:SelectAll"));
        Assert.Equal("terminate:", service.GetBoundSelector("role:Quit"));

        Assert.True(service.TryInvokeItem("app.custom"));
        Assert.Equal(1, customClicks);

        service.SetItemEnabled("app.custom", false);
        Assert.False(service.IsItemEnabled("app.custom"));
        Assert.False(service.TryInvokeItem("app.custom"));

        service.SetItemChecked("app.opt", true);
        Assert.True(service.IsItemChecked("app.opt"));
    }
}
