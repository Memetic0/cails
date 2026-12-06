using System.Runtime.InteropServices;

#if CAILS_LINUX
var abi = Cails.Platform.Linux.Interop.LinuxNativeShim.GetAbiVersion();
var ping = Cails.Platform.Linux.Interop.LinuxNativeShim.Ping(42);
if (abi != 100 || ping != (42 ^ 0xCA115))
{
    Console.Error.WriteLine($"Linux native ABI mismatch: abi={abi}, ping={ping}");
    return 1;
}

Console.WriteLine($"NativeAOT Linux static link OK: abi={abi}, ping=0x{ping:X}");
return 0;
#elif CAILS_MACOS
var abi = Cails.Platform.MacOS.Interop.MacOSNativeShim.GetAbiVersion();
var ping = Cails.Platform.MacOS.Interop.MacOSNativeShim.Ping(42);
if (abi != 100 || ping != (42 ^ 0xCA115))
{
    Console.Error.WriteLine($"macOS native ABI mismatch: abi={abi}, ping={ping}");
    return 1;
}

Console.WriteLine($"NativeAOT macOS static link OK: abi={abi}, ping=0x{ping:X}");
return 0;
#else
Console.WriteLine($"Native link smoke skipped on {RuntimeInformation.OSDescription}");
return 0;
#endif
