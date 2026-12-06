using Cails.Platform.Abstractions.Menus;
using Cails.Platform.Abstractions.Menus.Types;
using Cails.Platform.Abstractions.Windowing;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux GTK menu service scaffold (full GtkMenuBar/GtkAccelGroup integration completed in Phase 5).
/// </summary>
public sealed class LinuxMenuService : IMenuService
{
    /// <inheritdoc />
    public void SetApplicationMenu(MenuDefinition menu) => ArgumentNullException.ThrowIfNull(menu);

    /// <inheritdoc />
    public void ShowContextMenu(IWindowHandle window, MenuDefinition menu, int? x = null, int? y = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(menu);
    }
}
