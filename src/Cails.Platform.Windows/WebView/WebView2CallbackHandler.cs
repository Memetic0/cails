using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.WebView;

internal sealed unsafe class WebView2CallbackHandler : IDisposable
{
    private static readonly nint CompletionVtable = AllocateCompletionVtable();
    private static readonly nint EventVtable = AllocateEventVtable();

    private readonly Action<int, nint>? _onCompleted;
    private readonly Action<nint, nint>? _onEvent;
    private readonly GCHandle _selfHandle;
    private readonly nint _comPtr;
    private int _refCount = 1;
    private int _disposed;

    private WebView2CallbackHandler(Action<int, nint>? onCompleted, Action<nint, nint>? onEvent)
    {
        _onCompleted = onCompleted;
        _onEvent = onEvent;
        _selfHandle = GCHandle.Alloc(this);
        var mem = (nint*)NativeMemory.Alloc((nuint)(2 * sizeof(nint)));
        mem[0] = onCompleted is not null ? CompletionVtable : EventVtable;
        mem[1] = GCHandle.ToIntPtr(_selfHandle);
        _comPtr = (nint)mem;
    }

    internal static WebView2CallbackHandler CreateCompletion(Action<int, nint> callback) => new(callback, null);

    internal static WebView2CallbackHandler CreateEvent(Action<nint, nint> callback) => new(null, callback);

    internal nint ComPointer => _comPtr;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            ReleaseCore();
        }
    }

    private uint AddRefCore() => (uint)Interlocked.Increment(ref _refCount);

    private uint ReleaseCore()
    {
        var remaining = Interlocked.Decrement(ref _refCount);
        if (remaining <= 0)
        {
            NativeMemory.Free((void*)_comPtr);
            if (_selfHandle.IsAllocated) { _selfHandle.Free(); }
            return 0;
        }

        return (uint)remaining;
    }

    private static WebView2CallbackHandler? FromComPtr(nint thisPtr)
    {
        if (thisPtr == 0) { return null; }
        var handlePtr = ((nint*)thisPtr)[1];
        return handlePtr != 0 ? GCHandle.FromIntPtr(handlePtr).Target as WebView2CallbackHandler : null;
    }

    private static nint AllocateCompletionVtable()
    {
        var vtbl = (nint*)NativeMemory.AllocZeroed(4, (nuint)sizeof(nint));
        vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&QueryInterface;
        vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&AddRef;
        vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&Release;
        vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, int, nint, int>)&InvokeCompletion;
        return (nint)vtbl;
    }

    private static nint AllocateEventVtable()
    {
        var vtbl = (nint*)NativeMemory.AllocZeroed(4, (nuint)sizeof(nint));
        vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&QueryInterface;
        vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&AddRef;
        vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&Release;
        vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, nint, int>)&InvokeEvent;
        return (nint)vtbl;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(nint thisPtr, Guid* riid, nint* ppvObject)
    {
        if (ppvObject is null || riid is null) { return unchecked((int)0x80004003); }
        try
        {
            if (FromComPtr(thisPtr) is { } handler)
            {
                _ = handler.AddRefCore();
                *ppvObject = thisPtr;
                return 0;
            }

            *ppvObject = 0;
            return unchecked((int)0x80004002);
        }
        catch { *ppvObject = 0; return unchecked((int)0x80004005); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRef(nint thisPtr)
    {
        try { return FromComPtr(thisPtr) is { } h ? h.AddRefCore() : 0; }
        catch { return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Release(nint thisPtr)
    {
        try { return FromComPtr(thisPtr) is { } h ? h.ReleaseCore() : 0; }
        catch { return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int InvokeCompletion(nint thisPtr, int hresult, nint arg)
    {
        try { FromComPtr(thisPtr)?._onCompleted?.Invoke(hresult, arg); return 0; }
        catch { return unchecked((int)0x80004005); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int InvokeEvent(nint thisPtr, nint sender, nint args)
    {
        try { FromComPtr(thisPtr)?._onEvent?.Invoke(sender, args); return 0; }
        catch { return unchecked((int)0x80004005); }
    }
}
