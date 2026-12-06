using Cails.Platform.Abstractions.Menus.Types;

namespace Cails.Platform.Abstractions.Menus;

/// <summary>
/// Fluent builder DSL for constructing immutable cross-platform <see cref="MenuDefinition"/> hierarchies
/// supporting action items, submenus, checkboxes, mutually exclusive radio groups, separators, and OS roles.
/// </summary>
public sealed class MenuBuilder
{
    private readonly List<MenuItemDefinition> _items = [];
    private int _autoId;

    private MenuBuilder()
    {
    }

    /// <summary>Creates a new <see cref="MenuBuilder"/> instance.</summary>
    public static MenuBuilder Create() => new();

    /// <summary>Adds a clickable action item.</summary>
    public MenuBuilder Item(string label, Action onClick, string? id = null, bool enabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onClick);
        _items.Add(new MenuItemDefinition(id ?? NextId("item"), label, MenuItemKind.Action, Enabled: enabled, OnClick: onClick));
        return this;
    }

    /// <summary>Adds a clickable action item with a cross-platform keyboard accelerator.</summary>
    public MenuBuilder Item(string label, string accelerator, Action onClick, string? id = null, bool enabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(accelerator);
        ArgumentNullException.ThrowIfNull(onClick);
        _ = AcceleratorParser.Parse(accelerator);
        _items.Add(new MenuItemDefinition(id ?? NextId("item"), label, MenuItemKind.Action, Accelerator: accelerator, Enabled: enabled, OnClick: onClick));
        return this;
    }

    /// <summary>Adds a toggleable checkbox menu item.</summary>
    public MenuBuilder Checkbox(
        string label,
        bool isChecked,
        Action<bool> onToggle,
        string? accelerator = null,
        string? id = null,
        bool enabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onToggle);
        if (!string.IsNullOrWhiteSpace(accelerator)) { _ = AcceleratorParser.Parse(accelerator); }

        var state = isChecked;
        _items.Add(new MenuItemDefinition(
            id ?? NextId("check"),
            label,
            MenuItemKind.Checkbox,
            Accelerator: accelerator,
            Enabled: enabled,
            Checked: isChecked,
            OnClick: () =>
            {
                state = !state;
                onToggle(state);
            }));
        return this;
    }

    /// <summary>Adds a group of mutually exclusive radio menu items.</summary>
    public MenuBuilder RadioGroup(
        string groupName,
        IReadOnlyList<(string Id, string Label)> choices,
        string selectedId,
        Action<string> onSelect)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupName);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(onSelect);

        foreach (var (choiceId, label) in choices)
        {
            var captured = choiceId;
            _items.Add(new MenuItemDefinition(
                captured,
                label,
                MenuItemKind.Radio,
                Checked: string.Equals(choiceId, selectedId, StringComparison.Ordinal),
                Role: $"radio:{groupName}",
                OnClick: () => onSelect(captured)));
        }

        return this;
    }

    /// <summary>Adds a visual separator divider.</summary>
    public MenuBuilder Separator()
    {
        _items.Add(new MenuItemDefinition(NextId("sep"), string.Empty, MenuItemKind.Separator));
        return this;
    }

    /// <summary>Adds a standard operating-system role item (e.g., Copy, Paste, Quit).</summary>
    public MenuBuilder Role(
        MenuRole role,
        string? label = null,
        string? accelerator = null,
        Action? onClick = null,
        string? id = null)
    {
        if (role == MenuRole.None)
        {
            throw new ArgumentException("MenuRole.None is not a valid role item.", nameof(role));
        }

        var (defaultLabel, defaultAccel) = GetRoleDefaults(role);
        var resolvedAccel = accelerator ?? defaultAccel;
        if (!string.IsNullOrWhiteSpace(resolvedAccel)) { _ = AcceleratorParser.Parse(resolvedAccel); }

        _items.Add(new MenuItemDefinition(
            id ?? $"role:{role}",
            label ?? defaultLabel,
            MenuItemKind.Role,
            Accelerator: resolvedAccel,
            Role: role.ToString(),
            OnClick: onClick));
        return this;
    }

    /// <summary>Adds a standard Undo role item.</summary>
    public MenuBuilder Undo(string? label = null) => Role(MenuRole.Undo, label);
    /// <summary>Adds a standard Redo role item.</summary>
    public MenuBuilder Redo(string? label = null) => Role(MenuRole.Redo, label);
    /// <summary>Adds a standard Cut role item.</summary>
    public MenuBuilder Cut(string? label = null) => Role(MenuRole.Cut, label);
    /// <summary>Adds a standard Copy role item.</summary>
    public MenuBuilder Copy(string? label = null) => Role(MenuRole.Copy, label);
    /// <summary>Adds a standard Paste role item.</summary>
    public MenuBuilder Paste(string? label = null) => Role(MenuRole.Paste, label);
    /// <summary>Adds a standard Select All role item.</summary>
    public MenuBuilder SelectAll(string? label = null) => Role(MenuRole.SelectAll, label);
    /// <summary>Adds a standard Quit role item.</summary>
    public MenuBuilder Quit(string label = "Quit", Action? onQuit = null) => Role(MenuRole.Quit, label, onClick: onQuit);

    /// <summary>Adds a nested submenu container.</summary>
    public MenuBuilder Submenu(string label, Action<MenuBuilder> configure, string? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(configure);
        var child = new MenuBuilder();
        configure(child);
        _items.Add(new MenuItemDefinition(id ?? NextId("sub"), label, MenuItemKind.Submenu, Submenu: child.Build().Items));
        return this;
    }

    /// <summary>Builds the immutable <see cref="MenuDefinition"/>.</summary>
    public MenuDefinition Build() => new([.. _items]);

    private string NextId(string prefix) => $"{prefix}_{++_autoId}";

    private static (string Label, string? Accel) GetRoleDefaults(MenuRole role) => role switch
    {
        MenuRole.Undo => ("Undo", "CmdOrCtrl+Z"),
        MenuRole.Redo => ("Redo", "CmdOrCtrl+Shift+Z"),
        MenuRole.Cut => ("Cut", "CmdOrCtrl+X"),
        MenuRole.Copy => ("Copy", "CmdOrCtrl+C"),
        MenuRole.Paste => ("Paste", "CmdOrCtrl+V"),
        MenuRole.SelectAll => ("Select All", "CmdOrCtrl+A"),
        MenuRole.Minimize => ("Minimize", "CmdOrCtrl+M"),
        MenuRole.Zoom => ("Zoom", null),
        MenuRole.CloseWindow => ("Close Window", "CmdOrCtrl+W"),
        MenuRole.FullScreen => ("Toggle Full Screen", "F11"),
        MenuRole.About => ("About", null),
        MenuRole.Hide => ("Hide", "CmdOrCtrl+H"),
        MenuRole.HideOthers => ("Hide Others", "Alt+CmdOrCtrl+H"),
        MenuRole.Unhide => ("Show All", null),
        MenuRole.Quit => ("Quit", "CmdOrCtrl+Q"),
        _ => (role.ToString(), null),
    };
}
