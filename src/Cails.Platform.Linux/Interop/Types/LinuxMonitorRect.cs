using System.Runtime.InteropServices;

namespace Cails.Platform.Linux.Interop.Types;

[StructLayout(LayoutKind.Sequential)]
internal struct LinuxMonitorRect
{
    public int X;
    public int Y;
    public int W;
    public int H;
    public int WorkX;
    public int WorkY;
    public int WorkW;
    public int WorkH;
    public double Scale;
    public int IsPrimary;
}
