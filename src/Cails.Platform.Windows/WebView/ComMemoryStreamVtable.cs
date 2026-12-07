using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Platform.Windows.Interop.Types;

namespace Cails.Platform.Windows.WebView;

internal static unsafe class ComMemoryStreamVtable
{
    private const int HResultOk = 0;
    private const int HResultPointer = unchecked((int)0x80004003);
    private const int HResultNoInterface = unchecked((int)0x80004002);
    private const int HResultFail = unchecked((int)0x80004005);
    private const int HResultInvalidFunction = unchecked((int)0x80030001);
    private const int HResultAccessDenied = unchecked((int)0x80030005);

    private static readonly Guid IUnknownIid = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid ISequentialStreamIid = new("0C733A30-2A1C-11CE-ADE5-00AA0044773D");
    private static readonly Guid IStreamIid = new("0000000C-0000-0000-C000-000000000046");

    internal static readonly nint SharedVtable = AllocateVtable();

    private static nint AllocateVtable()
    {
        var vtbl = (nint*)NativeMemory.AllocZeroed(14, (nuint)sizeof(nint));
        vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&QueryInterface;
        vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&AddRef;
        vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&Release;
        vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)&Read;
        vtbl[4] = (nint)(delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)&WriteNotSupported;
        vtbl[5] = (nint)(delegate* unmanaged[Stdcall]<nint, long, uint, ulong*, int>)&Seek;
        vtbl[6] = (nint)(delegate* unmanaged[Stdcall]<nint, ulong, int>)&SetSizeNotSupported;
        vtbl[7] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, ulong, ulong*, ulong*, int>)&CopyTo;
        vtbl[8] = (nint)(delegate* unmanaged[Stdcall]<nint, uint, int>)&Commit;
        vtbl[9] = (nint)(delegate* unmanaged[Stdcall]<nint, int>)&Revert;
        vtbl[10] = (nint)(delegate* unmanaged[Stdcall]<nint, ulong, ulong, uint, int>)&LockRegionNotSupported;
        vtbl[11] = (nint)(delegate* unmanaged[Stdcall]<nint, ulong, ulong, uint, int>)&UnlockRegionNotSupported;
        vtbl[12] = (nint)(delegate* unmanaged[Stdcall]<nint, Win32StatStg*, uint, int>)&Stat;
        vtbl[13] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&Clone;
        return (nint)vtbl;
    }

    private static ComMemoryStreamAdapter? FromComPtr(nint thisPtr)
    {
        if (thisPtr == 0) { return null; }
        var handlePtr = ((nint*)thisPtr)[1];
        return handlePtr != 0 ? GCHandle.FromIntPtr(handlePtr).Target as ComMemoryStreamAdapter : null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(nint thisPtr, Guid* riid, nint* ppvObject)
    {
        if (ppvObject is null || riid is null) { return HResultPointer; }
        try
        {
            if ((*riid == IUnknownIid || *riid == ISequentialStreamIid || *riid == IStreamIid)
                && FromComPtr(thisPtr) is { } adapter)
            {
                _ = adapter.AddRefCore();
                *ppvObject = thisPtr;
                return HResultOk;
            }

            *ppvObject = 0;
            return HResultNoInterface;
        }
        catch { *ppvObject = 0; return HResultFail; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRef(nint thisPtr)
    {
        try { return FromComPtr(thisPtr) is { } s ? s.AddRefCore() : 0; }
        catch { return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Release(nint thisPtr)
    {
        try { return FromComPtr(thisPtr) is { } s ? (uint)s.ReleaseCore() : 0; }
        catch { return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Read(nint thisPtr, byte* pv, uint cb, uint* pcbRead)
    {
        if (pv is null) { return HResultPointer; }
        try { return FromComPtr(thisPtr) is { } s ? s.ReadCore(pv, cb, pcbRead) : HResultPointer; }
        catch { return HResultFail; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int WriteNotSupported(nint thisPtr, byte* pv, uint cb, uint* pcbWritten) => HResultAccessDenied;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Seek(nint thisPtr, long dlibMove, uint dwOrigin, ulong* plibNewPosition)
    {
        try { return FromComPtr(thisPtr) is { } s ? s.SeekCore(dlibMove, dwOrigin, plibNewPosition) : HResultPointer; }
        catch { return HResultFail; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int SetSizeNotSupported(nint thisPtr, ulong libNewSize) => HResultAccessDenied;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int CopyTo(nint thisPtr, nint pstm, ulong cb, ulong* pcbRead, ulong* pcbWritten)
    {
        if (pstm == 0) { return HResultPointer; }
        try { return FromComPtr(thisPtr) is { } s ? s.CopyToCore(pstm, cb, pcbRead, pcbWritten) : HResultPointer; }
        catch { return HResultFail; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Commit(nint thisPtr, uint grfCommitFlags) => HResultOk;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Revert(nint thisPtr) => HResultOk;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int LockRegionNotSupported(nint thisPtr, ulong libOffset, ulong cb, uint dwLockType) => HResultInvalidFunction;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int UnlockRegionNotSupported(nint thisPtr, ulong libOffset, ulong cb, uint dwLockType) => HResultInvalidFunction;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Stat(nint thisPtr, Win32StatStg* pstatstg, uint grfStatFlag)
    {
        if (pstatstg is null) { return HResultPointer; }
        try { return FromComPtr(thisPtr) is { } s ? s.StatCore(pstatstg, grfStatFlag) : HResultPointer; }
        catch { return HResultFail; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Clone(nint thisPtr, nint* ppstm)
    {
        if (ppstm is null) { return HResultPointer; }
        try { return FromComPtr(thisPtr) is { } s ? s.CloneCore(ppstm) : HResultPointer; }
        catch { *ppstm = 0; return HResultFail; }
    }
}
