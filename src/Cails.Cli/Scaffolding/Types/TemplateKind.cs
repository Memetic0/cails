namespace Cails.Cli.Scaffolding.Types;

/// <summary>
/// Built-in frontend project templates supported by <c>cails init -t &lt;template&gt;</c>.
/// </summary>
public enum TemplateKind
{
    /// <summary>React 19 + Vite 8 + TypeScript.</summary>
    ReactTs = 0,

    /// <summary>Vue 3.5+ + Vite 8 + TypeScript.</summary>
    VueTs = 1,

    /// <summary>Angular v22 standalone zoneless + Signals + @angular/build + TypeScript 6.</summary>
    AngularTs = 2,

    /// <summary>Svelte 5 runes + Vite 8 + TypeScript.</summary>
    SvelteTs = 3,

    /// <summary>SolidJS + Vite 8 + TypeScript.</summary>
    SolidTs = 4,

    /// <summary>Vanilla TypeScript + Vite 8.</summary>
    VanillaTs = 5,
}
