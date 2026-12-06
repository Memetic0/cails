using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Cails.Platform.Windows.WebView;

/// <summary>
/// AOT-safe unmanaged COM <c>IStream</c> vtable adapter exposing a C# <see cref="ReadOnlyMemory{T}"/> buffer
/// directly to WebView2's <c>CreateWebResourceResponse</c> with zero temporary files and zero reflection.
/// </summary>
public sealed unsafe class ComMemoryStreamAdapter : IDisposable
{
    private static readonly Guid IUnknownIid = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid IStreamIid = new("0000000C-0000-0000-C000-000000000046");
    private static readonly nint SharedVtable = AllocateVtable();

    private readonly ReadOnlyMemory<byte> _data;
    private readonly GCHandle _selfHandle;
    private readonly nint _comObjectPtr;
    private int _position;
    private int _refCount = 1;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="ComMemoryStreamAdapter"/> class.</summary>
    public ComMemoryStreamAdapter(ReadOnlyMemory<byte> data)
    {
        _data = data;
        _selfHandle = GCHandle.Alloc(this);
        var mem = (nint*)NativeMemory.Alloc((nuint)(2 * sizeof(nint)));
        mem[0] = SharedVtable;
        mem[1] = GCHandle.ToIntPtr(_selfHandle);
        _comObjectPtr = (nint)mem;
    }

    /// <summary>Gets the unmanaged COM <c>IStream*</c> pointer.</summary>
    public nint ComPointer => _comObjectPtr;

    /// <summary>Gets the current COM reference count.</summary>
    public int ReferenceCount => Volatile.Read(ref _refCount);

    /// <summary>Gets the current read cursor offset in bytes.</summary>
    public int Position => Volatile.Read(ref _position);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            ReleaseCore();
        }
    }

    private uint AddRefCore() => (uint)Interlocked.Increment(ref _refCount);

    private int ReleaseCore()
    {
        var remaining = Interlocked.Decrement(ref _refCount);
        if (remaining <= 0)
        {
            NativeMemory.Free((void*)_comObjectPtr);
            if (_selfHandle.IsAllocated) { _selfHandle.Free(); }
            return 0;
        }

        return remaining;
    }

    private static ComMemoryStreamAdapter? FromComPtr(nint thisPtr)
    {
        var handlePtr = ((nint*)thisPtr)[1];
        return GCHandle.FromIntPtr(handlePtr).Target as ComMemoryStreamAdapter;
    }

    private static nint AllocateVtable()
    {
        var vtbl = (nint*)NativeMemory.AllocZeroed(14, (nuint)sizeof(nint));
        vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&QueryInterface;
        vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&AddRef;
        vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&Release;
        vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)&Read;
        vtbl[4] = (nint)(delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)&WriteNotSupported;
        vtbl[5] = (nint)(delegate* unmanaged[Stdcall]<nint, long, uint, ulong*, int>)&Seek;
        return (nint)vtbl;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(nint thisPtr, Guid* riid, nint* ppvObject)
    {
        if (ppvObject is null || riid is null) { return unchecked((int)0x80004003); }
        if ((*riid == IUnknownIid || *riid == IStreamIid) && FromComPtr(thisPtr) is { } adapter)
        {
            _ = adapter.AddRefCore();
            *ppvObject = thisPtr;
            return 0;
        }

        *ppvObject = 0;
        return unchecked((int)0x80004002); // E_NOINTERFACE
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRef(nint thisPtr)
        => FromComPtr(thisPtr) is { } s ? s.AddRefCore() : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Release(nint thisPtr)
        => FromComPtr(thisPtr) is { } s ? (uint)s.ReleaseCore() : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Read(nint thisPtr, byte* pv, uint cb, uint* pcbRead)
    {
        var stream = FromComPtr(thisPtr);
        if (stream is null || pv is null) { return unchecked((int)0x80004003); }

        var available = stream._data.Length - stream._position;
        var toCopy = (int)Math.Min(cb, (uint)Math.Max(0, available));
        if (toCopy > 0)
        {
            stream._data.Span.Slice(stream._position, toCopy).CopyTo(new Span<byte>(pv, toCopy));
            stream._position += toCopy;
        }

        if (pcbRead is not null) { *pcbRead = (uint)toCopy; }
        return toCopy < cb ? 1 : 0; // S_FALSE when EOF reached, S_OK otherwise
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int WriteNotSupported(nint thisPtr, byte* pv, uint cb, uint* pcbWritten)
        => unchecked((int)0x80030005); // STG_E_ACCESSDENIED

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Seek(nint thisPtr, long dlibMove, uint dwOrigin, ulong* plibNewPosition)
    {
        var stream = FromComPtr(thisPtr);
        if (stream is null) { return unchecked((int)0x80004003); }

        var target = dwOrigin switch
        {
            0 => dlibMove,
            1 => stream._position + dlibMove,
            2 => stream._data.Length + dlibMove,
            _ => -1L,
        };

        if (target < 0 || target > stream._data.Length) { return unchecked((int)0x80030019); }
        stream._position = (int)target;
        if (plibNewPosition is not null) { *plibNewPosition = (ulong)stream._position; }
        return 0;
    }
}
