namespace Cails.Generators.Models;

/// <summary>
/// Immutable generated TypeScript file entry containing its relative path and LF-normalized content.
/// </summary>
public sealed class GeneratedFileModel : IEquatable<GeneratedFileModel>
{
    public GeneratedFileModel(string relativePath, string content)
    {
        RelativePath = relativePath ?? throw new ArgumentNullException(nameof(relativePath));
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }

    public string RelativePath { get; }
    public string Content { get; }

    public bool Equals(GeneratedFileModel? other)
        => other is not null
            && string.Equals(RelativePath, other.RelativePath, StringComparison.Ordinal)
            && string.Equals(Content, other.Content, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is GeneratedFileModel other && Equals(other);

    public override int GetHashCode() => HashCombiner.Combine(RelativePath, Content);
}
