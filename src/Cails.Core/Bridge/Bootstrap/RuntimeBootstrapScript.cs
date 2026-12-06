using System.Reflection;

namespace Cails.Core.Bridge.Bootstrap;

/// <summary>
/// Loads the embedded minified <c>@cails/runtime</c> DocumentStart IIFE bootstrap script compiled into <c>Cails.Core</c>.
/// </summary>
public static class RuntimeBootstrapScript
{
    private const string ResourceName = "Cails.Core.Bridge.cails-runtime.iife.js";
    private static readonly Lazy<string> CachedScript = new(LoadScript);

    /// <summary>Gets the UTF-8 JavaScript source injected at DocumentStart into every Cails WebView.</summary>
    public static string GetSource() => CachedScript.Value;

    private static string LoadScript()
    {
        var assembly = typeof(RuntimeBootstrapScript).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded bootstrap resource '{ResourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
