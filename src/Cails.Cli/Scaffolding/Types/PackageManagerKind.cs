namespace Cails.Cli.Scaffolding.Types;

/// <summary>
/// Supported JavaScript/TypeScript package managers for <c>cails init --pm</c>.
/// </summary>
public enum PackageManagerKind
{
    /// <summary>Node Package Manager (<c>npm</c>).</summary>
    Npm = 0,

    /// <summary>Performant npm (<c>pnpm</c>).</summary>
    Pnpm = 1,

    /// <summary>Bun package manager and runtime (<c>bun</c>).</summary>
    Bun = 2,

    /// <summary>Yarn package manager (<c>yarn</c>).</summary>
    Yarn = 3,
}
