using System.Runtime.InteropServices;

namespace Cails.Platform.MacOS.Interop.Types;

[StructLayout(LayoutKind.Sequential)]
internal struct MacOSMonitorRect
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
