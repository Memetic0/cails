namespace Cails.Platform.Windows.Menus;

/// <summary>
/// Maps normalized cross-platform accelerator key names to Win32 virtual-key (<c>VK_*</c>) codes.
/// </summary>
public static class WindowsVirtualKeyMapper
{
    /// <summary>
    /// Returns the Win32 virtual-key code for <paramref name="key"/>, or <c>0</c> if unmapped.
    /// </summary>
    public static ushort ToVirtualKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (key.Length == 1)
        {
            var ch = char.ToUpperInvariant(key[0]);
            if (ch is (>= 'A' and <= 'Z') or (>= '0' and <= '9')) { return ch; }
            return ch switch { ',' => 0xBC, '.' => 0xBE, '/' => 0xBF, '-' => 0xBD, '=' => 0xBB, _ => 0 };
        }

        if (key.StartsWith('F') && int.TryParse(key.AsSpan(1), out var fn) && fn is >= 1 and <= 24)
        {
            return (ushort)(0x6F + fn);
        }

        return key switch
        {
            "Enter" => 0x0D,
            "Escape" => 0x1B,
            "Tab" => 0x09,
            "Space" => 0x20,
            "Backspace" => 0x08,
            "Delete" => 0x2E,
            "Up" => 0x26,
            "Down" => 0x28,
            "Left" => 0x25,
            "Right" => 0x27,
            _ => 0,
        };
    }
}
