using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop.Types;

/// <summary>Win32 <c>RECT</c> structure.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Win32Rect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}
