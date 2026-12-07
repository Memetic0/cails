using System.Runtime.InteropServices;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Windows.Interop;
using Cails.Platform.Windows.WebView;

namespace Cails.Platform.Windows.Dialogs;

internal static unsafe class Win32ComFileDialog
{
    private const uint SigdnFileSysPath = 0x80058000;
    private static readonly Guid ClsidFileOpenDialog = new("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
    private static readonly Guid IidIFileOpenDialog = new("D57C7288-D4AD-4768-BE02-9D969532D960");
    private static readonly Guid ClsidFileSaveDialog = new("C0B4E2F3-BA21-4773-8DBA-335EC946EB8B");
    private static readonly Guid IidIFileSaveDialog = new("84BCCD23-5FDE-4CDB-AEA4-AF64B83D78AB");
    private static readonly Guid IidIShellItem = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");

    internal static IReadOnlyList<string> ShowOpen(OpenFileDialogOptions options, nint ownerHwnd)
    {
        if (!OperatingSystem.IsWindows()) { return []; }
        if (Ole32Interop.CoCreateInstance(in ClsidFileOpenDialog, 0, Ole32Interop.ClsctxInprocServer, in IidIFileOpenDialog, out var dlg) != 0 || dlg == 0)
        {
            return [];
        }

        try
        {
            var vtbl = *(nint**)dlg;
            ConfigureCommon(dlg, vtbl, WindowsDialogSpecMapper.ToOpenDialogFlags(options), options.Title, null, options.DefaultDirectory, options.Filters);
            if (((delegate* unmanaged[Stdcall]<nint, nint, int>)vtbl[3])(dlg, ownerHwnd) != 0) { return []; }

            nint arrayPtr = 0;
            if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[27])(dlg, &arrayPtr) != 0 || arrayPtr == 0) { return []; }

            try
            {
                var arrVtbl = *(nint**)arrayPtr;
                uint count = 0;
                if (((delegate* unmanaged[Stdcall]<nint, uint*, int>)arrVtbl[7])(arrayPtr, &count) != 0 || count == 0) { return []; }

                var results = new List<string>((int)count);
                for (uint i = 0; i < count; i++)
                {
                    nint itemPtr = 0;
                    if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)arrVtbl[8])(arrayPtr, i, &itemPtr) == 0 && itemPtr != 0)
                    {
                        try
                        {
                            if (ReadShellItemPath(itemPtr) is { } path) { results.Add(path); }
                        }
                        finally { WebView2EventAdapter.ReleaseCom(itemPtr); }
                    }
                }

                return results;
            }
            finally { WebView2EventAdapter.ReleaseCom(arrayPtr); }
        }
        finally { WebView2EventAdapter.ReleaseCom(dlg); }
    }

    internal static string? ShowSave(SaveFileDialogOptions options, nint ownerHwnd)
    {
        if (!OperatingSystem.IsWindows()) { return null; }
        if (Ole32Interop.CoCreateInstance(in ClsidFileSaveDialog, 0, Ole32Interop.ClsctxInprocServer, in IidIFileSaveDialog, out var dlg) != 0 || dlg == 0)
        {
            return null;
        }

        try
        {
            var vtbl = *(nint**)dlg;
            ConfigureCommon(dlg, vtbl, WindowsDialogSpecMapper.ToSaveDialogFlags(options), options.Title, options.DefaultFileName, options.DefaultDirectory, options.Filters);
            if (((delegate* unmanaged[Stdcall]<nint, nint, int>)vtbl[3])(dlg, ownerHwnd) != 0) { return null; }

            nint itemPtr = 0;
            if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)vtbl[20])(dlg, &itemPtr) != 0 || itemPtr == 0) { return null; }
            try { return ReadShellItemPath(itemPtr); }
            finally { WebView2EventAdapter.ReleaseCom(itemPtr); }
        }
        finally { WebView2EventAdapter.ReleaseCom(dlg); }
    }

    private static void ConfigureCommon(
        nint dlg, nint* vtbl, uint extraFlags, string? title, string? fileName, string? initialDir, IReadOnlyList<FileDialogFilter>? filters)
    {
        uint currentOpts = 0;
        if (((delegate* unmanaged[Stdcall]<nint, uint*, int>)vtbl[10])(dlg, &currentOpts) == 0)
        {
            _ = ((delegate* unmanaged[Stdcall]<nint, uint, int>)vtbl[9])(dlg, currentOpts | extraFlags);
        }

        if (!string.IsNullOrWhiteSpace(title))
        {
            fixed (char* ptr = title) { _ = ((delegate* unmanaged[Stdcall]<nint, char*, int>)vtbl[17])(dlg, ptr); }
        }

        if (!string.IsNullOrWhiteSpace(fileName))
        {
            fixed (char* ptr = fileName) { _ = ((delegate* unmanaged[Stdcall]<nint, char*, int>)vtbl[15])(dlg, ptr); }
        }

        if (!string.IsNullOrWhiteSpace(initialDir)
            && Ole32Interop.SHCreateItemFromParsingName(initialDir, 0, in IidIShellItem, out var folderItem) == 0
            && folderItem != 0)
        {
            try { _ = ((delegate* unmanaged[Stdcall]<nint, nint, int>)vtbl[12])(dlg, folderItem); }
            finally { WebView2EventAdapter.ReleaseCom(folderItem); }
        }

        var specs = WindowsDialogSpecMapper.ToFilterSpecs(filters);
        if (specs.Count > 0)
        {
            var nativePairs = stackalloc nint[specs.Count * 2];
            var allocated = new List<nint>(specs.Count * 2);
            try
            {
                for (var i = 0; i < specs.Count; i++)
                {
                    var namePtr = Marshal.StringToCoTaskMemUni(specs[i].DisplayName);
                    var patPtr = Marshal.StringToCoTaskMemUni(specs[i].PatternSpec);
                    allocated.Add(namePtr);
                    allocated.Add(patPtr);
                    nativePairs[i * 2] = namePtr;
                    nativePairs[(i * 2) + 1] = patPtr;
                }

                _ = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)vtbl[4])(dlg, (uint)specs.Count, nativePairs);
            }
            finally
            {
                foreach (var ptr in allocated) { Marshal.FreeCoTaskMem(ptr); }
            }
        }
    }

    private static string? ReadShellItemPath(nint shellItem)
    {
        var vtbl = *(nint**)shellItem;
        nint namePtr = 0;
        if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)vtbl[5])(shellItem, SigdnFileSysPath, &namePtr) != 0 || namePtr == 0)
        {
            return null;
        }

        try { return Marshal.PtrToStringUni(namePtr); }
        finally { Ole32Interop.CoTaskMemFree(namePtr); }
    }
}
