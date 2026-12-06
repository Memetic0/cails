using System.Text;
using Cails.Platform.Abstractions.Menus.Types;

namespace Cails.Platform.Linux.Menus;

/// <summary>
/// Formats cross-platform parsed keyboard accelerators into GTK <c>gtk_accelerator_parse</c> strings.
/// </summary>
public static class LinuxAcceleratorFormatter
{
    /// <summary>
    /// Converts a <see cref="ParsedAcceleratorInfo"/> into a GTK accelerator string (e.g., <c>&lt;Control&gt;&lt;Shift&gt;s</c>).
    /// </summary>
    public static string ToAcceleratorString(ParsedAcceleratorInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var sb = new StringBuilder();
        if (info.Modifiers.HasFlag(AcceleratorModifiers.Ctrl)) { sb.Append("<Control>"); }
        if (info.Modifiers.HasFlag(AcceleratorModifiers.Shift)) { sb.Append("<Shift>"); }
        if (info.Modifiers.HasFlag(AcceleratorModifiers.Alt)) { sb.Append("<Alt>"); }
        if (info.Modifiers.HasFlag(AcceleratorModifiers.Meta)) { sb.Append("<Super>"); }

        var gtkKey = info.Key.Length == 1 ? info.Key.ToLowerInvariant() : info.Key switch
        {
            "Enter" => "Return",
            "Space" => "space",
            "Escape" => "Escape",
            "Backspace" => "BackSpace",
            "Delete" => "Delete",
            _ => info.Key,
        };
        sb.Append(gtkKey);
        return sb.ToString();
    }
}
