namespace Cails.Platform.Abstractions.Menus.Types;

/// <summary>
/// Immutable root menu definition containing top-level menu items.
/// </summary>
/// <param name="Items">Ordered list of top-level menu items.</param>
public sealed record MenuDefinition(IReadOnlyList<MenuItemDefinition> Items);
