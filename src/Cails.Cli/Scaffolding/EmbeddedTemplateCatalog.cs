using System.Reflection;

namespace Cails.Cli.Scaffolding;

/// <summary>
/// Loads embedded template files and vendored <c>@cails/runtime</c> ESM assets from the <c>Cails.Cli</c> assembly.
/// </summary>
public static class EmbeddedTemplateCatalog
{
    private const string TemplatesPrefix = "Cails.Cli.Templates.";
    private const string VendorPrefix = "Cails.Cli.VendorRuntime.";

    private static readonly Assembly CliAssembly = typeof(EmbeddedTemplateCatalog).Assembly;

    /// <summary>Reads an embedded template resource under <c>Templates/</c> using slash-delimited relative paths.</summary>
    public static string ReadTemplate(string relativeTemplatePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeTemplatePath);

        var normalized = relativeTemplatePath.Replace('\\', '/').TrimStart('/');
        var resourceName = TemplatesPrefix + ToEmbeddedResourceSuffix(normalized);
        return ReadResourceText(resourceName);
    }

    /// <summary>Reads a vendored <c>@cails/runtime</c> asset (<c>index.js</c> or <c>index.d.ts</c>).</summary>
    public static string ReadVendorRuntimeAsset(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        return ReadResourceText(VendorPrefix + fileName);
    }

    private static string ReadResourceText(string resourceName)
    {
        using var stream = CliAssembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded CLI template resource '{resourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ToEmbeddedResourceSuffix(string slashPath)
    {
        var lastSlash = slashPath.LastIndexOf('/');
        if (lastSlash < 0)
        {
            return slashPath;
        }

        var dir = slashPath[..lastSlash];
        var file = slashPath[(lastSlash + 1)..];
        var sanitizedDir = dir.Replace('-', '_').Replace('/', '.');
        return $"{sanitizedDir}.{file}";
    }
}
