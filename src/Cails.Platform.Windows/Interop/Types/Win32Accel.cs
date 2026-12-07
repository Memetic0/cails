using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop.Types;

[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal struct Win32Accel
{
    public byte FVirt;
    public ushort Key;
    public ushort Cmd;
}
