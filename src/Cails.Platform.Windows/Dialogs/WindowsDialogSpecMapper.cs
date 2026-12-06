using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Windows.Dialogs.Types;

namespace Cails.Platform.Windows.Dialogs;

/// <summary>
/// Maps cross-platform Cails dialog options to Win32 COM <c>IFileDialog</c> (<c>FOS_*</c>) and <c>MessageBoxW</c> (<c>MB_*</c>) flags.
/// </summary>
public static class WindowsDialogSpecMapper
{
    /// <summary>Win32 <c>FOS_FORCEFILESYSTEM</c>.</summary>
    public const uint FosForceFileSystem = 0x00000040;
    /// <summary>Win32 <c>FOS_PICKFOLDERS</c>.</summary>
    public const uint FosPickFolders = 0x00000020;
    /// <summary>Win32 <c>FOS_ALLOWMULTISELECT</c>.</summary>
    public const uint FosAllowMultiSelect = 0x00000200;
    /// <summary>Win32 <c>FOS_PATHMUSTEXIST</c>.</summary>
    public const uint FosPathMustExist = 0x00000800;
    /// <summary>Win32 <c>FOS_FILEMUSTEXIST</c>.</summary>
    public const uint FosFileMustExist = 0x00001000;
    /// <summary>Win32 <c>FOS_OVERWRITEPROMPT</c>.</summary>
    public const uint FosOverwritePrompt = 0x00000002;

    /// <summary>Computes Win32 <c>FILEOPENDIALOGOPTIONS</c> flags for an open dialog.</summary>
    public static uint ToOpenDialogFlags(OpenFileDialogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var flags = FosForceFileSystem | FosPathMustExist;
        if (options.SelectDirectories) { flags |= FosPickFolders; }
        else { flags |= FosFileMustExist; }
        if (options.AllowMultiple) { flags |= FosAllowMultiSelect; }
        return flags;
    }

    /// <summary>Computes Win32 <c>FILEOPENDIALOGOPTIONS</c> flags for a save dialog.</summary>
    public static uint ToSaveDialogFlags(SaveFileDialogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return FosForceFileSystem | FosPathMustExist | FosOverwritePrompt;
    }

    /// <summary>Converts Cails file filters to Win32 <c>COMDLG_FILTERSPEC</c> entries.</summary>
    public static IReadOnlyList<WindowsFileFilterSpec> ToFilterSpecs(IReadOnlyList<FileDialogFilter>? filters)
    {
        if (filters is null || filters.Count == 0) { return []; }
        var specs = new List<WindowsFileFilterSpec>(filters.Count);
        foreach (var filter in filters)
        {
            var globs = filter.Extensions.Select(static ext =>
                ext.Contains('*', StringComparison.Ordinal) ? ext : "*." + ext.TrimStart('.'));
            specs.Add(new WindowsFileFilterSpec(filter.DisplayName, string.Join(';', globs)));
        }

        return specs;
    }

    /// <summary>Computes Win32 <c>MessageBoxW</c> / <c>TaskDialog</c> icon and button flags.</summary>
    public static uint ToMessageBoxFlags(MessageDialogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        uint buttons = options.Buttons switch
        {
            MessageDialogButtons.OkCancel => 0x00000001,
            MessageDialogButtons.YesNo => 0x00000004,
            _ => 0x00000000,
        };

        uint icon = options.Kind switch
        {
            MessageDialogKind.Warning => 0x00000030,
            MessageDialogKind.Error => 0x00000010,
            MessageDialogKind.Question => 0x00000020,
            _ => 0x00000040,
        };

        return buttons | icon;
    }
}
