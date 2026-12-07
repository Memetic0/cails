using Cails.Cli.Scaffolding.Types;

namespace Cails.Cli.Scaffolding;

/// <summary>
/// Resolves package-manager commands, lockfile conventions, and config files for a given
/// <see cref="PackageManagerKind"/> and <see cref="TemplateKind"/>.
/// </summary>
public sealed record PackageManagerProfile(
    PackageManagerKind Kind,
    string Name,
    string InstallCommand,
    string BuildCommand,
    string DevCommand,
    string ExpectedLockfile,
    string ConfigFileRelativePath,
    string ConfigFileContent)
{
    /// <summary>Parses a CLI package manager slug (<c>npm</c>, <c>pnpm</c>, <c>bun</c>, <c>yarn</c>).</summary>
    public static bool TryParseKind(string? value, out PackageManagerKind kind)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "npm": kind = PackageManagerKind.Npm; return true;
            case "pnpm": kind = PackageManagerKind.Pnpm; return true;
            case "bun": kind = PackageManagerKind.Bun; return true;
            case "yarn": kind = PackageManagerKind.Yarn; return true;
            default: kind = PackageManagerKind.Pnpm; return false;
        }
    }

    /// <summary>Parses a CLI template slug (<c>react-ts</c>, <c>vue-ts</c>, <c>angular-ts</c>, <c>svelte-ts</c>, <c>solid-ts</c>, <c>vanilla-ts</c>).</summary>
    public static bool TryParseTemplate(string? value, out TemplateKind template)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "react-ts": template = TemplateKind.ReactTs; return true;
            case "vue-ts": template = TemplateKind.VueTs; return true;
            case "angular-ts": template = TemplateKind.AngularTs; return true;
            case "svelte-ts": template = TemplateKind.SvelteTs; return true;
            case "solid-ts": template = TemplateKind.SolidTs; return true;
            case "vanilla-ts": template = TemplateKind.VanillaTs; return true;
            default: template = TemplateKind.ReactTs; return false;
        }
    }

    /// <summary>Returns the canonical CLI slug for <paramref name="template"/>.</summary>
    public static string GetTemplateSlug(TemplateKind template) => template switch
    {
        TemplateKind.ReactTs => "react-ts",
        TemplateKind.VueTs => "vue-ts",
        TemplateKind.AngularTs => "angular-ts",
        TemplateKind.SvelteTs => "svelte-ts",
        TemplateKind.SolidTs => "solid-ts",
        TemplateKind.VanillaTs => "vanilla-ts",
        _ => "react-ts",
    };

    /// <summary>Builds the command and config profile for <paramref name="pm"/> and <paramref name="template"/>.</summary>
    public static PackageManagerProfile For(PackageManagerKind pm, TemplateKind template)
    {
        var isAngular = template == TemplateKind.AngularTs;
        return pm switch
        {
            PackageManagerKind.Npm => new PackageManagerProfile(
                pm, "npm", "npm install", "npm run build",
                isAngular ? "npm run start -- --port {port} --host 127.0.0.1" : "npm run dev -- --port {port} --strictPort",
                "package-lock.json", ".npmrc", "fund=false\naudit=false\nlegacy-peer-deps=true\n"),

            PackageManagerKind.Pnpm => new PackageManagerProfile(
                pm, "pnpm", "pnpm install", "pnpm run build",
                isAngular ? "pnpm run start -- --port {port} --host 127.0.0.1" : "pnpm run dev -- --port {port} --strictPort",
                "pnpm-lock.yaml", ".npmrc", "shamefully-hoist=false\nstrict-peer-dependencies=false\n"),

            PackageManagerKind.Bun => new PackageManagerProfile(
                pm, "bun", "bun install", "bun run build",
                isAngular ? "bun run start --port {port} --host 127.0.0.1" : "bun run dev --port {port} --strictPort",
                "bun.lock", "bunfig.toml", "[install]\nauto = \"disable\"\n"),

            PackageManagerKind.Yarn => new PackageManagerProfile(
                pm, "yarn", "yarn install", "yarn build",
                isAngular ? "yarn start --port {port} --host 127.0.0.1" : "yarn dev --port {port} --strictPort",
                "yarn.lock", ".yarnrc.yml", "nodeLinker: node-modules\n"),

            _ => throw new ArgumentOutOfRangeException(nameof(pm), pm, "Unsupported package manager."),
        };
    }
}
