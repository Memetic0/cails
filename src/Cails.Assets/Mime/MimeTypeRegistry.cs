using System.Collections.Frozen;

namespace Cails.Assets.Mime;

/// <summary>
/// Built-in O(1) MIME type registry covering 65+ web document, script, font, media, and binary formats.
/// </summary>
public sealed class MimeTypeRegistry : IMimeTypeResolver
{
    /// <summary>Gets the shared default <see cref="MimeTypeRegistry"/> instance.</summary>
    public static MimeTypeRegistry Default { get; } = new();

    /// <summary>Gets the fallback MIME type returned for unknown extensions.</summary>
    public const string DefaultContentType = "application/octet-stream";

    private static readonly FrozenDictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        // Documents & Text (UTF-8)
        [".html"] = "text/html; charset=utf-8",
        [".htm"] = "text/html; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".js"] = "text/javascript; charset=utf-8",
        [".mjs"] = "text/javascript; charset=utf-8",
        [".cjs"] = "text/javascript; charset=utf-8",
        [".ts"] = "text/typescript; charset=utf-8",
        [".jsx"] = "text/jsx; charset=utf-8",
        [".tsx"] = "text/tsx; charset=utf-8",
        [".json"] = "application/json; charset=utf-8",
        [".map"] = "application/json; charset=utf-8",
        [".webmanifest"] = "application/manifest+json; charset=utf-8",
        [".txt"] = "text/plain; charset=utf-8",
        [".md"] = "text/markdown; charset=utf-8",
        [".csv"] = "text/csv; charset=utf-8",
        [".tsv"] = "text/tab-separated-values; charset=utf-8",
        [".xml"] = "application/xml; charset=utf-8",
        [".xhtml"] = "application/xhtml+xml; charset=utf-8",
        [".yaml"] = "application/yaml; charset=utf-8",
        [".yml"] = "application/yaml; charset=utf-8",
        [".toml"] = "application/toml; charset=utf-8",
        [".vtt"] = "text/vtt; charset=utf-8",
        [".ics"] = "text/calendar; charset=utf-8",
        [".rtf"] = "application/rtf",

        // Images
        [".svg"] = "image/svg+xml",
        [".svgz"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".jfif"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".avif"] = "image/avif",
        [".apng"] = "image/apng",
        [".jxl"] = "image/jxl",
        [".ico"] = "image/x-icon",
        [".bmp"] = "image/bmp",
        [".tif"] = "image/tiff",
        [".tiff"] = "image/tiff",

        // Fonts
        [".woff2"] = "font/woff2",
        [".woff"] = "font/woff",
        [".ttf"] = "font/ttf",
        [".otf"] = "font/otf",
        [".eot"] = "application/vnd.ms-fontobject",

        // Audio
        [".mp3"] = "audio/mpeg",
        [".wav"] = "audio/wav",
        [".ogg"] = "audio/ogg",
        [".oga"] = "audio/ogg",
        [".opus"] = "audio/opus",
        [".flac"] = "audio/flac",
        [".aac"] = "audio/aac",
        [".m4a"] = "audio/mp4",
        [".weba"] = "audio/webm",
        [".mid"] = "audio/midi",

        // Video
        [".mp4"] = "video/mp4",
        [".m4v"] = "video/mp4",
        [".webm"] = "video/webm",
        [".ogv"] = "video/ogg",
        [".mov"] = "video/quicktime",
        [".mkv"] = "video/x-matroska",

        // WebAssembly, 3D, Documents & Archives
        [".wasm"] = "application/wasm",
        [".pdf"] = "application/pdf",
        [".zip"] = "application/zip",
        [".gz"] = "application/gzip",
        [".br"] = "application/x-br",
        [".tar"] = "application/x-tar",
        [".7z"] = "application/x-7z-compressed",
        [".epub"] = "application/epub+zip",
        [".glb"] = "model/gltf-binary",
        [".gltf"] = "model/gltf+json",
        [".obj"] = "model/obj",
        [".stl"] = "model/stl",
        [".sqlite"] = "application/vnd.sqlite3",
        [".bin"] = "application/octet-stream",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the total number of registered file extensions.</summary>
    public static int RegisteredCount => Map.Count;

    /// <inheritdoc />
    public string Resolve(string pathOrExtension)
    {
        if (string.IsNullOrWhiteSpace(pathOrExtension))
        {
            return DefaultContentType;
        }

        var ext = pathOrExtension.StartsWith('.') && !pathOrExtension.Contains('/')
            ? pathOrExtension
            : Path.GetExtension(pathOrExtension);

        return !string.IsNullOrEmpty(ext) && Map.TryGetValue(ext, out var mime)
            ? mime
            : DefaultContentType;
    }
}
