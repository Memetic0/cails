using System.Security;
using System.Text;
using Cails.Cli.Bindings;
using Cails.Cli.Manifest;
using Cails.Cli.Scaffolding.Types;

namespace Cails.Cli.Scaffolding;

/// <summary>
/// Scaffolds complete C# + TypeScript Cails projects from embedded templates and runs initial binding generation.
/// </summary>
public static class ProjectScaffolder
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Scaffolds a full Cails project into <see cref="ScaffoldProjectOptions.OutputDirectory"/>.</summary>
    public static void Scaffold(ScaffoldProjectOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var root = Path.GetFullPath(options.OutputDirectory);
        Directory.CreateDirectory(root);

        var projectName = TemplateTokenSubstitutor.ToCSharpIdentifier(options.ProjectName);
        var slug = TemplateTokenSubstitutor.ToPackageSlug(options.ProjectName);
        var appId = string.IsNullOrWhiteSpace(options.ApplicationId) ? $"com.cails.{slug.Replace('-', '_')}" : options.ApplicationId;
        if (!ManifestValidator.IsValidIdentifier(appId))
        {
            throw new ArgumentException(
                $"Invalid application identifier '{appId}'. Expected a reverse-DNS identifier (e.g., 'com.example.myapp').",
                nameof(options));
        }

        var pm = PackageManagerProfile.For(options.PackageManager, options.Template);
        var tokens = BuildTokens(projectName, slug, appId, options.Template, pm, options.CailsRepoRoot);

        WriteTemplate(root, "shared/cails.json.tmpl", "cails.json", tokens);
        WriteTemplate(root, "shared/gitignore.tmpl", ".gitignore", tokens);
        WriteTemplate(root, "shared/Solution.sln.tmpl", $"{projectName}.sln", tokens);
        WriteTemplate(root, "shared/src/App.csproj.tmpl", $"src/{projectName}/{projectName}.csproj", tokens);
        WriteTemplate(root, "shared/src/Program.cs.tmpl", $"src/{projectName}/Program.cs", tokens);
        WriteTemplate(root, "shared/src/Contracts/GreetReply.cs.tmpl", $"src/{projectName}/Contracts/GreetReply.cs", tokens);
        WriteTemplate(root, "shared/src/Contracts/GreetedEvent.cs.tmpl", $"src/{projectName}/Contracts/GreetedEvent.cs", tokens);
        WriteTemplate(root, "shared/src/Services/GreetService.cs.tmpl", $"src/{projectName}/Services/GreetService.cs", tokens);
        WriteTemplate(root, "shared/tests/AppTests.csproj.tmpl", $"tests/{projectName}.Tests/{projectName}.Tests.csproj", tokens);
        WriteTemplate(root, "shared/tests/GreetServiceTests.cs.tmpl", $"tests/{projectName}.Tests/GreetServiceTests.cs", tokens);

        foreach (var (source, target) in FrontendTemplateManifest.GetFiles(options.Template))
        {
            WriteTemplate(root, source, target, tokens);
        }

        WriteFile(Path.Combine(root, "frontend", pm.ConfigFileRelativePath), pm.ConfigFileContent);
        WriteVendoredRuntime(Path.Combine(root, "frontend", "vendor", "@cails", "runtime"));

        var csprojPath = Path.Combine(root, "src", projectName, $"{projectName}.csproj");
        var bindingsDir = Path.Combine(root, "frontend", "src", "bindings");
        RoslynProjectBindingsGenerator.Generate(csprojPath, bindingsDir, ct: ct);
    }

    private static Dictionary<string, string> BuildTokens(
        string projectName, string slug, string appId, TemplateKind template, PackageManagerProfile pm, string? cailsRepoRoot)
    {
        var rawRepoRoot = string.IsNullOrWhiteSpace(cailsRepoRoot) ? null : Path.GetFullPath(cailsRepoRoot).Replace('\\', '/');
        var repoRoot = rawRepoRoot is null ? null : SecurityElement.Escape(rawRepoRoot);
        var appRefs = repoRoot is not null
            ? $"""
                  <ProjectReference Include="{repoRoot}/src/Cails/Cails.csproj" />
                  <ProjectReference Include="{repoRoot}/src/Cails.Generators/Cails.Generators.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" GlobalPropertiesToRemove="PublishAot;PublishTrimmed;PublishSingleFile;SelfContained;RuntimeIdentifier;OptimizationPreference;StripSymbols" />
              """
            : """
                  <PackageReference Include="Cails" Version="0.3.0" />
              """;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ProjectName"] = projectName,
            ["ProjectSlug"] = slug,
            ["ApplicationId"] = appId,
            ["TemplateName"] = PackageManagerProfile.GetTemplateSlug(template),
            ["PackageManager"] = pm.Name,
            ["InstallCommand"] = pm.InstallCommand,
            ["BuildCommand"] = pm.BuildCommand,
            ["DevCommand"] = pm.DevCommand,
            ["DistDir"] = "frontend/dist",
            ["BindingsOutDir"] = "frontend/src/bindings",
            ["CailsReferencesBlock"] = appRefs,
            ["CailsSdkTargetsImport"] = repoRoot is not null
                ? $"  <Import Project=\"{repoRoot}/src/Cails.Sdk/build/Cails.Sdk.props\" />\n  <Import Project=\"{repoRoot}/src/Cails.Sdk/build/Cails.Sdk.targets\" />"
                : string.Empty,
        };
    }

    /// <summary>
    /// Refreshes the vendored <c>@cails/runtime</c> files in <paramref name="frontendDir"/> when present so
    /// existing projects stay in sync after upgrading the <c>cails</c> CLI.
    /// </summary>
    /// <returns><see langword="true"/> if any vendored file was created or updated.</returns>
    public static bool SyncVendoredRuntimeIfPresent(string frontendDir)
    {
        if (string.IsNullOrWhiteSpace(frontendDir)) { return false; }
        var vendorDir = Path.Combine(Path.GetFullPath(frontendDir), "vendor", "@cails", "runtime");
        if (!Directory.Exists(vendorDir)) { return false; }
        return WriteVendoredRuntime(vendorDir);
    }

    private static bool WriteVendoredRuntime(string vendorDir)
    {
        const string pkgJson = """
            {
              "name": "@cails/runtime",
              "version": "0.3.0",
              "type": "module",
              "main": "./index.js",
              "types": "./index.d.ts",
              "exports": {
                ".": {
                  "types": "./index.d.ts",
                  "default": "./index.js"
                }
              }
            }
            """;

        var changed = false;
        changed |= WriteFileIfChanged(Path.Combine(vendorDir, "package.json"), pkgJson + "\n");
        changed |= WriteFileIfChanged(Path.Combine(vendorDir, "index.js"), EmbeddedTemplateCatalog.ReadVendorRuntimeAsset("index.js"));
        changed |= WriteFileIfChanged(Path.Combine(vendorDir, "index.d.ts"), EmbeddedTemplateCatalog.ReadVendorRuntimeAsset("index.d.ts"));
        return changed;
    }

    private static bool WriteFileIfChanged(string fullPath, string content)
    {
        if (File.Exists(fullPath) && string.Equals(File.ReadAllText(fullPath, Utf8NoBom), content, StringComparison.Ordinal))
        {
            return false;
        }

        WriteFile(fullPath, content);
        return true;
    }

    private static void WriteTemplate(string root, string resourceRelPath, string targetRelPath, IReadOnlyDictionary<string, string> tokens)
    {
        var raw = EmbeddedTemplateCatalog.ReadTemplate(resourceRelPath);
        var rendered = TemplateTokenSubstitutor.Substitute(raw, tokens).Replace("\r\n", "\n", StringComparison.Ordinal);
        WriteFile(Path.Combine(root, targetRelPath), rendered);
    }

    private static void WriteFile(string fullPath, string content)
    {
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(dir)) { Directory.CreateDirectory(dir); }
        File.WriteAllText(fullPath, content, Utf8NoBom);
    }
}
