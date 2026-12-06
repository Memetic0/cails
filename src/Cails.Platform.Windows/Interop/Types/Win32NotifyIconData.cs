using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop.Types;

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal unsafe struct Win32NotifyIconData
{
    public uint CbSize;
    public nint HWnd;
    public uint UId;
    public uint UFlags;
    public uint UCallbackMessage;
    public nint HIcon;
    public fixed char SzTip[128];
}
