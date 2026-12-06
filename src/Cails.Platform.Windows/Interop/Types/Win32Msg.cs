using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop.Types;

/// <summary>Win32 <c>MSG</c> structure used by <c>GetMessageW</c> / <c>DispatchMessageW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Win32Msg
{
    public nint Hwnd;
    public uint Message;
    public nuint WParam;
    public nint LParam;
    public uint Time;
    public Win32Point Pt;
}
