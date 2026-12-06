using Cails.Platform.Abstractions.Menus.Types;

namespace Cails.Platform.Abstractions.Menus;

/// <summary>
/// Cross-platform parser and OS formatter for keyboard shortcuts such as <c>CmdOrCtrl+Shift+S</c>.
/// </summary>
public static class AcceleratorParser
{
    /// <summary>
    /// Parses <paramref name="accelerator"/> for the specified platform (or current OS when omitted).
    /// </summary>
    /// <param name="accelerator">Accelerator expression (e.g., <c>CmdOrCtrl+S</c>).</param>
    /// <param name="isMacOS">Whether to resolve <c>CmdOrCtrl</c> to macOS <c>Cmd</c> (<see langword="true"/>) or <c>Ctrl</c> (<see langword="false"/>).</param>
    /// <returns>The parsed accelerator metadata.</returns>
    public static ParsedAcceleratorInfo Parse(string accelerator, bool? isMacOS = null)
    {
        if (!TryParse(accelerator, isMacOS ?? OperatingSystem.IsMacOS(), out var parsed) || parsed is null)
        {
            throw new FormatException($"Invalid keyboard accelerator '{accelerator}'.");
        }

        return parsed;
    }

    /// <summary>
    /// Attempts to parse <paramref name="accelerator"/> for the specified target OS.
    /// </summary>
    public static bool TryParse(string? accelerator, bool isMacOS, out ParsedAcceleratorInfo? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(accelerator))
        {
            return false;
        }

        var parts = accelerator.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        var mods = AcceleratorModifiers.None;
        string? key = null;

        for (var i = 0; i < parts.Length; i++)
        {
            var token = parts[i];
            if (i < parts.Length - 1)
            {
                if (!TryParseModifier(token, isMacOS, out var mod))
                {
                    return false;
                }

                mods |= mod;
            }
            else
            {
                key = NormalizeKey(token);
            }
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        parsed = new ParsedAcceleratorInfo(mods, key, FormatDisplay(mods, key));
        return true;
    }

    private static bool TryParseModifier(string token, bool isMacOS, out AcceleratorModifiers modifier)
    {
        modifier = token.ToUpperInvariant() switch
        {
            "CMDORCTRL" or "COMMANDORCONTROL" => isMacOS ? AcceleratorModifiers.Meta : AcceleratorModifiers.Ctrl,
            "CMD" or "COMMAND" or "META" or "SUPER" => AcceleratorModifiers.Meta,
            "CTRL" or "CONTROL" => AcceleratorModifiers.Ctrl,
            "ALT" or "OPTION" => AcceleratorModifiers.Alt,
            "SHIFT" => AcceleratorModifiers.Shift,
            _ => AcceleratorModifiers.None,
        };
        return modifier != AcceleratorModifiers.None;
    }

    private static string NormalizeKey(string token)
    {
        if (token.Length == 1) { return char.ToUpperInvariant(token[0]).ToString(); }
        return token.ToUpperInvariant() switch
        {
            "RETURN" or "ENTER" => "Enter",
            "ESC" or "ESCAPE" => "Escape",
            "SPACE" or "SPACEBAR" => "Space",
            "TAB" => "Tab",
            "BACKSPACE" => "Backspace",
            "DEL" or "DELETE" => "Delete",
            "UP" => "Up",
            "DOWN" => "Down",
            "LEFT" => "Left",
            "RIGHT" => "Right",
            _ => token.StartsWith('f') || token.StartsWith('F') ? token.ToUpperInvariant() : token,
        };
    }

    private static string FormatDisplay(AcceleratorModifiers mods, string key)
    {
        var parts = new List<string>(5);
        if (mods.HasFlag(AcceleratorModifiers.Meta)) { parts.Add("Cmd"); }
        if (mods.HasFlag(AcceleratorModifiers.Ctrl)) { parts.Add("Ctrl"); }
        if (mods.HasFlag(AcceleratorModifiers.Alt)) { parts.Add("Alt"); }
        if (mods.HasFlag(AcceleratorModifiers.Shift)) { parts.Add("Shift"); }
        parts.Add(key);
        return string.Join('+', parts);
    }
}
