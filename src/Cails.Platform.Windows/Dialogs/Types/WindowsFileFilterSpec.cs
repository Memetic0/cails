namespace Cails.Platform.Windows.Dialogs.Types;

/// <summary>
/// Win32 <c>COMDLG_FILTERSPEC</c> pair mapping a display label to semicolon-separated glob patterns.
/// </summary>
public sealed record WindowsFileFilterSpec(string DisplayName, string PatternSpec);
