using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Cails.Platform.Windows.Interop.Types;

namespace Cails.Conformance.Tests.Windows;

internal sealed unsafe class FakeWebView2ComEnvironment : IDisposable
{
    private readonly List<nint> _allocs = [];
    private readonly List<GCHandle> _handles = [];
    private readonly GCHandle _selfHandle;

    internal nint EnvironmentPtr { get; }
    internal nint ControllerPtr { get; }
    internal nint WebViewPtr { get; }
    internal nint SettingsPtr { get; }

    internal bool ScriptEnabled { get; private set; }
    internal bool WebMessageEnabled { get; private set; }
    internal bool DevToolsEnabled { get; private set; }
    internal string? ResourceFilter { get; private set; }
    internal List<string> StartScripts { get; } = [];
    internal List<string> NavigatedUris { get; } = [];
    internal List<string> PostedMessages { get; } = [];
    internal bool DevToolsOpened { get; private set; }
    internal bool ControllerClosed { get; private set; }
    internal bool ReloadCalled { get; private set; }
    internal int LastResponseStatus { get; private set; }
    internal string LastResponseHeaders { get; private set; } = string.Empty;
    internal byte[] LastResponseBody { get; private set; } = [];
    internal bool DeferralCompleted { get; private set; }
    internal bool PutResponseCalled { get; private set; }
    internal bool NavigationCancelled { get; private set; }

    private nint _navHandler;
    private nint _msgHandler;
    private nint _resHandler;

    internal FakeWebView2ComEnvironment()
    {
        _selfHandle = GCHandle.Alloc(this);
        _handles.Add(_selfHandle);

        SettingsPtr = AllocComObject(16, vtbl =>
        {
            vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&NoopQi;
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[4] = (nint)(delegate* unmanaged[Stdcall]<nint, int, int>)&PutScriptEnabled;
            vtbl[6] = (nint)(delegate* unmanaged[Stdcall]<nint, int, int>)&PutWebMessageEnabled;
            vtbl[12] = (nint)(delegate* unmanaged[Stdcall]<nint, int, int>)&PutDevToolsEnabled;
            vtbl[14] = (nint)(delegate* unmanaged[Stdcall]<nint, int, int>)&PutContextMenus;
        });

        WebViewPtr = AllocComObject(60, vtbl =>
        {
            vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&NoopQi;
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&GetSettings;
            vtbl[5] = (nint)(delegate* unmanaged[Stdcall]<nint, char*, int>)&Navigate;
            vtbl[7] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, long*, int>)&AddNavStarting;
            vtbl[27] = (nint)(delegate* unmanaged[Stdcall]<nint, char*, nint, int>)&AddStartScript;
            vtbl[29] = (nint)(delegate* unmanaged[Stdcall]<nint, char*, nint, int>)&ExecuteScript;
            vtbl[31] = (nint)(delegate* unmanaged[Stdcall]<nint, int>)&Reload;
            vtbl[33] = (nint)(delegate* unmanaged[Stdcall]<nint, char*, int>)&PostMessageAsString;
            vtbl[34] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, long*, int>)&AddWebMsgReceived;
            vtbl[51] = (nint)(delegate* unmanaged[Stdcall]<nint, int>)&OpenDevTools;
            vtbl[55] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, long*, int>)&AddWebResRequested;
            vtbl[57] = (nint)(delegate* unmanaged[Stdcall]<nint, char*, uint, int>)&AddWebResFilter;
        });

        ControllerPtr = AllocComObject(28, vtbl =>
        {
            vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&NoopQi;
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[4] = (nint)(delegate* unmanaged[Stdcall]<nint, int, int>)&NoopInt;
            vtbl[6] = (nint)(delegate* unmanaged[Stdcall]<nint, Win32Rect, int>)&NoopRect;
            vtbl[24] = (nint)(delegate* unmanaged[Stdcall]<nint, int>)&CloseController;
            vtbl[25] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&GetCoreWebView2;
        });

        EnvironmentPtr = AllocComObject(8, vtbl =>
        {
            vtbl[0] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&NoopQi;
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, nint, int>)&CreateController;
            vtbl[4] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, int, char*, char*, nint*, int>)&CreateWebResourceResponse;
        });
    }

    internal void FireNavigationStarting(string uri)
    {
        NavigationCancelled = false;
        var uriPtr = AllocUtf16(uri);
        var args = AllocComObject(10, vtbl =>
        {
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&NavArgsGetUri;
            vtbl[8] = (nint)(delegate* unmanaged[Stdcall]<nint, int, int>)&NavArgsPutCancel;
        }, uriPtr);

        var hVtbl = *(nint**)_navHandler;
        _ = ((delegate* unmanaged[Stdcall]<nint, nint, nint, int>)hVtbl[3])(_navHandler, WebViewPtr, args);
    }

    internal void FireWebMessageReceived(string source, string message)
    {
        var sPtr = AllocUtf16(source);
        var mPtr = AllocUtf16(message);
        var args = AllocComObject(8, vtbl =>
        {
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&MsgArgsGetSource;
            vtbl[5] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&MsgArgsGetString;
        }, sPtr, mPtr);

        var hVtbl = *(nint**)_msgHandler;
        _ = ((delegate* unmanaged[Stdcall]<nint, nint, nint, int>)hVtbl[3])(_msgHandler, WebViewPtr, args);
    }

    internal void FireWebResourceRequested(string method, string uri)
    {
        DeferralCompleted = false;
        PutResponseCalled = false;
        var uPtr = AllocUtf16(uri);
        var mPtr = AllocUtf16(method);
        var req = AllocComObject(8, vtbl =>
        {
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&ReqGetUri;
            vtbl[5] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&ReqGetMethod;
        }, uPtr, mPtr);

        var deferral = AllocComObject(5, vtbl =>
        {
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, int>)&DeferralComplete;
        });

        var args = AllocComObject(8, vtbl =>
        {
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[3] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&ResArgsGetRequest;
            vtbl[5] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, int>)&ResArgsPutResponse;
            vtbl[6] = (nint)(delegate* unmanaged[Stdcall]<nint, nint*, int>)&ResArgsGetDeferral;
        }, req, deferral);

        var hVtbl = *(nint**)_resHandler;
        _ = ((delegate* unmanaged[Stdcall]<nint, nint, nint, int>)hVtbl[3])(_resHandler, WebViewPtr, args);
    }

    private delegate void VtblInit(nint* vtbl);

    private nint AllocComObject(int slots, VtblInit initVtbl, nint extra0 = 0, nint extra1 = 0)
    {
        var vtbl = (nint*)NativeMemory.AllocZeroed((nuint)slots, (nuint)sizeof(nint));
        initVtbl(vtbl);
        var obj = (nint*)NativeMemory.AllocZeroed(4, (nuint)sizeof(nint));
        obj[0] = (nint)vtbl;
        obj[1] = GCHandle.ToIntPtr(_selfHandle);
        obj[2] = extra0;
        obj[3] = extra1;
        _allocs.Add((nint)vtbl);
        _allocs.Add((nint)obj);
        return (nint)obj;
    }

    private nint AllocUtf16(string s)
    {
        var bytes = Encoding.Unicode.GetBytes(s + "\0");
        var ptr = (byte*)NativeMemory.Alloc((nuint)bytes.Length);
        bytes.CopyTo(new Span<byte>(ptr, bytes.Length));
        _allocs.Add((nint)ptr);
        return (nint)ptr;
    }

    private static FakeWebView2ComEnvironment Self(nint thisPtr)
        => (FakeWebView2ComEnvironment)GCHandle.FromIntPtr(((nint*)thisPtr)[1]).Target!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int NoopQi(nint p, Guid* g, nint* o) { *o = p; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static uint NoopRef(nint p) => 1;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int NoopInt(nint p, int v) => 0;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int NoopRect(nint p, Win32Rect r) => 0;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int PutScriptEnabled(nint p, int v) { Self(p).ScriptEnabled = v != 0; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int PutWebMessageEnabled(nint p, int v) { Self(p).WebMessageEnabled = v != 0; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int PutDevToolsEnabled(nint p, int v) { Self(p).DevToolsEnabled = v != 0; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int PutContextMenus(nint p, int v) => 0;
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int GetSettings(nint p, nint* o) { *o = Self(p).SettingsPtr; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int Navigate(nint p, char* u) { Self(p).NavigatedUris.Add(Marshal.PtrToStringUni((nint)u) ?? string.Empty); return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int AddNavStarting(nint p, nint h, long* t) { Self(p)._navHandler = h; *t = 1; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int AddStartScript(nint p, char* s, nint cb) { Self(p).StartScripts.Add(Marshal.PtrToStringUni((nint)s) ?? string.Empty); return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int Reload(nint p) { Self(p).ReloadCalled = true; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int PostMessageAsString(nint p, char* m) { Self(p).PostedMessages.Add(Marshal.PtrToStringUni((nint)m) ?? string.Empty); return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int AddWebMsgReceived(nint p, nint h, long* t) { Self(p)._msgHandler = h; *t = 2; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int OpenDevTools(nint p) { Self(p).DevToolsOpened = true; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int AddWebResRequested(nint p, nint h, long* t) { Self(p)._resHandler = h; *t = 3; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int AddWebResFilter(nint p, char* f, uint ctx) { Self(p).ResourceFilter = Marshal.PtrToStringUni((nint)f); return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int CloseController(nint p) { Self(p).ControllerClosed = true; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int GetCoreWebView2(nint p, nint* o) { *o = Self(p).WebViewPtr; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int NavArgsGetUri(nint p, nint* o) { *o = ((nint*)p)[2]; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int NavArgsPutCancel(nint p, int c) { Self(p).NavigationCancelled = c != 0; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int MsgArgsGetSource(nint p, nint* o) { *o = ((nint*)p)[2]; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int MsgArgsGetString(nint p, nint* o) { *o = ((nint*)p)[3]; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int ReqGetUri(nint p, nint* o) { *o = ((nint*)p)[2]; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int ReqGetMethod(nint p, nint* o) { *o = ((nint*)p)[3]; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int ResArgsGetRequest(nint p, nint* o) { *o = ((nint*)p)[2]; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int ResArgsPutResponse(nint p, nint r) { Self(p).PutResponseCalled = r != 0; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int ResArgsGetDeferral(nint p, nint* o) { *o = ((nint*)p)[3]; return 0; }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])] private static int DeferralComplete(nint p) { Self(p).DeferralCompleted = true; return 0; }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int CreateController(nint p, nint hwnd, nint handler)
    {
        var self = Self(p);
        var hVtbl = *(nint**)handler;
        _ = ((delegate* unmanaged[Stdcall]<nint, int, nint, int>)hVtbl[3])(handler, 0, self.ControllerPtr);
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int ExecuteScript(nint p, char* script, nint handler)
    {
        var self = Self(p);
        var resPtr = self.AllocUtf16("\"evaluated-ok\"");
        var hVtbl = *(nint**)handler;
        _ = ((delegate* unmanaged[Stdcall]<nint, int, nint, int>)hVtbl[3])(handler, 0, resPtr);
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int CreateWebResourceResponse(nint p, nint streamPtr, int status, char* reason, char* headers, nint* outResp)
    {
        var self = Self(p);
        self.LastResponseStatus = status;
        self.LastResponseHeaders = Marshal.PtrToStringUni((nint)headers) ?? string.Empty;

        var sVtbl = *(nint**)streamPtr;
        Win32StatStg stat = default;
        _ = ((delegate* unmanaged[Stdcall]<nint, Win32StatStg*, uint, int>)sVtbl[12])(streamPtr, &stat, 1);
        var buf = new byte[stat.CbSize];
        uint read = 0;
        fixed (byte* bPtr = buf)
        {
            _ = ((delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, int>)sVtbl[3])(streamPtr, bPtr, (uint)buf.Length, &read);
        }

        self.LastResponseBody = buf[..(int)read];
        *outResp = self.AllocComObject(4, vtbl =>
        {
            vtbl[1] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
            vtbl[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&NoopRef;
        });
        return 0;
    }

    public void Dispose()
    {
        foreach (var ptr in _allocs) { NativeMemory.Free((void*)ptr); }
        _allocs.Clear();
        foreach (var h in _handles) { if (h.IsAllocated) { h.Free(); } }
        _handles.Clear();
    }
}
