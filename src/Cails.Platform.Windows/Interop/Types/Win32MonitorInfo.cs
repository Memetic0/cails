using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.Interop.Types;

[StructLayout(LayoutKind.Sequential)]
internal struct Win32MonitorInfo
{
    public uint CbSize;
    public Win32Rect RcMonitor;
    public Win32Rect RcWork;
    public uint DwFlags;
}
