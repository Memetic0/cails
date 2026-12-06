using Cails.Platform.Abstractions.Menus.Types;

namespace Cails.Platform.MacOS.Menus;

/// <summary>
/// Maps standard Cails menu roles to AppKit responder-chain selectors so macOS Edit/App shortcuts
/// (such as <c>Cmd+C</c>, <c>Cmd+V</c>, <c>Cmd+A</c>) work seamlessly inside <c>WKWebView</c>.
/// </summary>
public static class MacOSRoleSelectorMapper
{
    /// <summary>Resolves the Objective-C selector name for a menu role, or <see langword="null"/> for custom items.</summary>
    public static string? ResolveSelector(string? roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            return null;
        }

        return roleName.Trim().ToUpperInvariant() switch
        {
            "UNDO" => "undo:",
            "REDO" => "redo:",
            "CUT" => "cut:",
            "COPY" => "copy:",
            "PASTE" => "paste:",
            "SELECTALL" => "selectAll:",
            "QUIT" => "terminate:",
            "HIDE" => "hide:",
            "ABOUT" => "orderFrontStandardAboutPanel:",
            _ => null,
        };
    }

    /// <summary>Resolves the default lowercase key equivalent for a standard macOS role.</summary>
    public static string ResolveKeyEquivalent(string? roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            return string.Empty;
        }

        return roleName.Trim().ToUpperInvariant() switch
        {
            "UNDO" => "z",
            "REDO" => "Z",
            "CUT" => "x",
            "COPY" => "c",
            "PASTE" => "v",
            "SELECTALL" => "a",
            "QUIT" => "q",
            "HIDE" => "h",
            _ => string.Empty,
        };
    }

    /// <summary>Checks whether a menu definition contains standard Edit role selectors needed by <c>WKWebView</c>.</summary>
    public static bool HasStandardEditRoles(MenuDefinition menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        var selectors = new HashSet<string>(StringComparer.Ordinal);
        CollectSelectors(menu.Items, selectors);
        return selectors.Contains("copy:") && selectors.Contains("paste:") && selectors.Contains("cut:") && selectors.Contains("selectAll:");
    }

    private static void CollectSelectors(IReadOnlyList<MenuItemDefinition> items, HashSet<string> selectors)
    {
        foreach (var item in items)
        {
            var sel = ResolveSelector(item.Role);
            if (sel is not null) { selectors.Add(sel); }
            if (item.Submenu is { Count: > 0 }) { CollectSelectors(item.Submenu, selectors); }
        }
    }
}
