using Cails.Cli.Scaffolding.Types;

namespace Cails.Cli.Scaffolding;

/// <summary>
/// Maps each supported <see cref="TemplateKind"/> to its embedded frontend template file entries.
/// </summary>
internal static class FrontendTemplateManifest
{
    public static IReadOnlyList<(string Source, string Target)> GetFiles(TemplateKind template) => template switch
    {
        TemplateKind.VanillaTs =>
        [
            ("vanilla-ts/package.json.tmpl", "frontend/package.json"),
            ("vanilla-ts/tsconfig.json.tmpl", "frontend/tsconfig.json"),
            ("vanilla-ts/vite.config.ts.tmpl", "frontend/vite.config.ts"),
            ("vanilla-ts/index.html.tmpl", "frontend/index.html"),
            ("vanilla-ts/src/style.css.tmpl", "frontend/src/style.css"),
            ("vanilla-ts/src/main.ts.tmpl", "frontend/src/main.ts"),
        ],
        TemplateKind.ReactTs =>
        [
            ("react-ts/package.json.tmpl", "frontend/package.json"),
            ("react-ts/tsconfig.json.tmpl", "frontend/tsconfig.json"),
            ("react-ts/vite.config.ts.tmpl", "frontend/vite.config.ts"),
            ("react-ts/index.html.tmpl", "frontend/index.html"),
            ("react-ts/src/styles.css.tmpl", "frontend/src/styles.css"),
            ("react-ts/src/App.tsx.tmpl", "frontend/src/App.tsx"),
            ("react-ts/src/main.tsx.tmpl", "frontend/src/main.tsx"),
        ],
        TemplateKind.VueTs =>
        [
            ("vue-ts/package.json.tmpl", "frontend/package.json"),
            ("vue-ts/tsconfig.json.tmpl", "frontend/tsconfig.json"),
            ("vue-ts/vite.config.ts.tmpl", "frontend/vite.config.ts"),
            ("vue-ts/index.html.tmpl", "frontend/index.html"),
            ("vue-ts/src/env.d.ts.tmpl", "frontend/src/env.d.ts"),
            ("vue-ts/src/styles.css.tmpl", "frontend/src/styles.css"),
            ("vue-ts/src/App.vue.tmpl", "frontend/src/App.vue"),
            ("vue-ts/src/main.ts.tmpl", "frontend/src/main.ts"),
        ],
        TemplateKind.SvelteTs =>
        [
            ("svelte-ts/package.json.tmpl", "frontend/package.json"),
            ("svelte-ts/tsconfig.json.tmpl", "frontend/tsconfig.json"),
            ("svelte-ts/svelte.config.js.tmpl", "frontend/svelte.config.js"),
            ("svelte-ts/vite.config.ts.tmpl", "frontend/vite.config.ts"),
            ("svelte-ts/index.html.tmpl", "frontend/index.html"),
            ("svelte-ts/src/vite-env.d.ts.tmpl", "frontend/src/vite-env.d.ts"),
            ("svelte-ts/src/styles.css.tmpl", "frontend/src/styles.css"),
            ("svelte-ts/src/App.svelte.tmpl", "frontend/src/App.svelte"),
            ("svelte-ts/src/main.ts.tmpl", "frontend/src/main.ts"),
        ],
        TemplateKind.SolidTs =>
        [
            ("solid-ts/package.json.tmpl", "frontend/package.json"),
            ("solid-ts/tsconfig.json.tmpl", "frontend/tsconfig.json"),
            ("solid-ts/vite.config.ts.tmpl", "frontend/vite.config.ts"),
            ("solid-ts/index.html.tmpl", "frontend/index.html"),
            ("solid-ts/src/styles.css.tmpl", "frontend/src/styles.css"),
            ("solid-ts/src/App.tsx.tmpl", "frontend/src/App.tsx"),
            ("solid-ts/src/main.tsx.tmpl", "frontend/src/main.tsx"),
        ],
        TemplateKind.AngularTs =>
        [
            ("angular-ts/package.json.tmpl", "frontend/package.json"),
            ("angular-ts/angular.json.tmpl", "frontend/angular.json"),
            ("angular-ts/tsconfig.json.tmpl", "frontend/tsconfig.json"),
            ("angular-ts/tsconfig.app.json.tmpl", "frontend/tsconfig.app.json"),
            ("angular-ts/src/index.html.tmpl", "frontend/src/index.html"),
            ("angular-ts/src/styles.css.tmpl", "frontend/src/styles.css"),
            ("angular-ts/src/main.ts.tmpl", "frontend/src/main.ts"),
            ("angular-ts/src/app/app.config.ts.tmpl", "frontend/src/app/app.config.ts"),
            ("angular-ts/src/app/app.ts.tmpl", "frontend/src/app/app.ts"),
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(template), template, "Unsupported template kind."),
    };
}
