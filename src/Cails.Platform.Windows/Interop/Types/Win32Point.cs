using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop.Types;

/// <summary>Win32 <c>POINT</c> structure.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Win32Point
{
    public int X;
    public int Y;
}
