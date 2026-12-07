using System.Runtime.InteropServices;
using Cails.Platform.Windows.Interop.Types;

namespace Cails.Platform.Windows.WebView;

/// <summary>
/// AOT-safe unmanaged COM <c>IStream</c> vtable adapter exposing a C# <see cref="ReadOnlyMemory{T}"/> buffer
/// directly to WebView2's <c>CreateWebResourceResponse</c> with zero temporary files and zero reflection.
/// </summary>
public sealed unsafe class ComMemoryStreamAdapter : IDisposable
{
    private const uint StgtyStream = 2;
    private const uint StatFlagNoName = 1;

    private readonly Lock _sync = new();
    private readonly ReadOnlyMemory<byte> _data;
    private readonly GCHandle _selfHandle;
    private readonly nint _comObjectPtr;
    private int _position;
    private int _refCount = 1;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="ComMemoryStreamAdapter"/> class.</summary>
    public ComMemoryStreamAdapter(ReadOnlyMemory<byte> data)
        : this(data, 0)
    {
    }

    private ComMemoryStreamAdapter(ReadOnlyMemory<byte> data, int initialPosition)
    {
        _data = data;
        _position = Math.Clamp(initialPosition, 0, data.Length);
        _selfHandle = GCHandle.Alloc(this);
        var mem = (nint*)NativeMemory.Alloc((nuint)(2 * sizeof(nint)));
        mem[0] = ComMemoryStreamVtable.SharedVtable;
        mem[1] = GCHandle.ToIntPtr(_selfHandle);
        _comObjectPtr = (nint)mem;
    }

    /// <summary>Gets the unmanaged COM <c>IStream*</c> pointer.</summary>
    public nint ComPointer => _comObjectPtr;

    /// <summary>Gets the current COM reference count.</summary>
    public int ReferenceCount => Volatile.Read(ref _refCount);

    /// <summary>Gets the current read cursor offset in bytes.</summary>
    public int Position
    {
        get { lock (_sync) { return _position; } }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            ReleaseCore();
        }
    }

    internal uint AddRefCore() => (uint)Interlocked.Increment(ref _refCount);

    internal int ReleaseCore()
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

    internal int ReadCore(byte* pv, uint cb, uint* pcbRead)
    {
        int toCopy;
        lock (_sync)
        {
            var available = _data.Length - _position;
            toCopy = (int)Math.Min(cb, (uint)Math.Max(0, available));
            if (toCopy > 0)
            {
                _data.Span.Slice(_position, toCopy).CopyTo(new Span<byte>(pv, toCopy));
                _position += toCopy;
            }
        }

        if (pcbRead is not null) { *pcbRead = (uint)toCopy; }
        return toCopy < cb ? 1 : 0; // S_FALSE when EOF reached, S_OK otherwise
    }

    internal int SeekCore(long dlibMove, uint dwOrigin, ulong* plibNewPosition)
    {
        int newPos;
        lock (_sync)
        {
            var target = dwOrigin switch
            {
                0 => dlibMove,
                1 => _position + dlibMove,
                2 => _data.Length + dlibMove,
                _ => -1L,
            };

            if (target < 0 || target > _data.Length) { return unchecked((int)0x80030019); }
            _position = (int)target;
            newPos = _position;
        }

        if (plibNewPosition is not null) { *plibNewPosition = (ulong)newPos; }
        return 0;
    }

    internal int CopyToCore(nint destStream, ulong cb, ulong* pcbRead, ulong* pcbWritten)
    {
        int start;
        int toCopy;
        lock (_sync)
        {
            var available = (ulong)Math.Max(0, _data.Length - _position);
            toCopy = (int)Math.Min(cb, available);
            start = _position;
            _position += toCopy;
        }

        uint written = 0;
        var hr = 0;
        if (toCopy > 0)
        {
            var destVtbl = *(nint**)destStream;
            var writeFn = (delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)destVtbl[4];
            fixed (byte* src = _data.Span.Slice(start, toCopy))
            {
                hr = writeFn(destStream, src, (uint)toCopy, &written);
            }
        }

        if (pcbRead is not null) { *pcbRead = (ulong)toCopy; }
        if (pcbWritten is not null) { *pcbWritten = written; }
        return hr;
    }

    internal int StatCore(Win32StatStg* stat, uint grfStatFlag)
    {
        *stat = default;
        stat->Type = StgtyStream;
        stat->CbSize = (ulong)_data.Length;
        if ((grfStatFlag & StatFlagNoName) == 0 && OperatingSystem.IsWindows())
        {
            stat->PwcsName = Marshal.StringToCoTaskMemUni("cails-memory-stream");
        }

        return 0;
    }

    internal int CloneCore(nint* ppstm)
    {
        int currentPos;
        lock (_sync) { currentPos = _position; }
        var clone = new ComMemoryStreamAdapter(_data, currentPos);
        *ppstm = clone.ComPointer;
        return 0;
    }
}
