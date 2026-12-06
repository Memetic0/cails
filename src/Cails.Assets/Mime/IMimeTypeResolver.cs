namespace Cails.Assets.Mime;

/// <summary>
/// Resolves MIME content types (including UTF-8 charsets for text formats) from asset paths or file extensions.
/// </summary>
public interface IMimeTypeResolver
{
    /// <summary>
    /// Resolves the MIME content type for the given path or extension.
    /// </summary>
    /// <param name="pathOrExtension">Asset path or file extension (with or without leading dot).</param>
    /// <returns>A MIME content type string.</returns>
    string Resolve(string pathOrExtension);
}
