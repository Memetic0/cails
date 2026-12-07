using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop.Types;

[StructLayout(LayoutKind.Sequential)]
internal struct Win32StatStg
{
    public nint PwcsName;
    public uint Type;
    public ulong CbSize;
    public ulong MTime;
    public ulong CTime;
    public ulong ATime;
    public uint GrfMode;
    public uint GrfLocksSupported;
    public Guid Clsid;
    public uint GrfStateBits;
    public uint Reserved;
}
