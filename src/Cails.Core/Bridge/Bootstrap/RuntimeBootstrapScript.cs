using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;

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

    /// <summary>
    /// Gets the DocumentStart bootstrap script gated to initialize <c>window.__cails</c> only when
    /// <c>window.location.origin</c> matches one of <paramref name="allowedOrigins"/>.
    /// </summary>
    public static string GetSource(IEnumerable<string>? allowedOrigins)
    {
        if (allowedOrigins is null)
        {
            return CachedScript.Value;
        }

        var sb = new StringBuilder(128 + CachedScript.Value.Length);
        sb.Append("window.__cails_allowed_origins=[");
        var first = true;
        foreach (var origin in allowedOrigins)
        {
            if (string.IsNullOrWhiteSpace(origin)) { continue; }
            if (!first) { sb.Append(','); }
            first = false;
            sb.Append('"')
              .Append(JavaScriptEncoder.UnsafeRelaxedJsonEscaping.Encode(origin.Trim().TrimEnd('/').ToLowerInvariant()))
              .Append('"');
        }

        if (first)
        {
            return CachedScript.Value;
        }

        sb.Append("];\n");
        sb.Append(CachedScript.Value);
        return sb.ToString();
    }

    private static string LoadScript()
    {
        var assembly = typeof(RuntimeBootstrapScript).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded bootstrap resource '{ResourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
