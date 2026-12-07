using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Cails.Sdk.Bindings;

/// <summary>
/// Reads generated TypeScript and <c>.proto</c> binding files from compiled assembly
/// <c>AssemblyMetadataAttribute</c> entries via <see cref="PEReader"/> without loading the assembly.
/// </summary>
public static class AssemblyBindingsExtractor
{
    /// <summary>Key prefix emitted by <c>Cails.Generators</c> on <c>AssemblyMetadataAttribute</c>.</summary>
    public const string MetadataKeyPrefix = "Cails.Binding:";

    /// <summary>
    /// Extracts all <c>Cails.Binding:*</c> entries from the compiled PE assembly at <paramref name="assemblyPath"/>.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Extract(string assemblyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyPath);

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        using var stream = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var peReader = new PEReader(stream);
        if (!peReader.HasMetadata)
        {
            return result;
        }

        var metadata = peReader.GetMetadataReader();
        foreach (var handle in metadata.CustomAttributes)
        {
            var attribute = metadata.GetCustomAttribute(handle);
            if (!IsAssemblyMetadataAttribute(metadata, attribute))
            {
                continue;
            }

            var valueReader = metadata.GetBlobReader(attribute.Value);
            if (valueReader.RemainingBytes < 4 || valueReader.ReadUInt16() != 0x0001)
            {
                continue;
            }

            var key = valueReader.ReadSerializedString();
            var value = valueReader.ReadSerializedString();
            if (key is null
                || !key.StartsWith(MetadataKeyPrefix, StringComparison.Ordinal)
                || value is null)
            {
                continue;
            }

            var relativePath = key[MetadataKeyPrefix.Length..];
            if (!string.IsNullOrWhiteSpace(relativePath))
            {
                result[relativePath] = value;
            }
        }

        return result;
    }

    private static bool IsAssemblyMetadataAttribute(MetadataReader metadata, CustomAttribute attribute)
    {
        if (attribute.Constructor.Kind != HandleKind.MemberReference)
        {
            return false;
        }

        var memberRef = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
        if (memberRef.Parent.Kind != HandleKind.TypeReference)
        {
            return false;
        }

        var typeRef = metadata.GetTypeReference((TypeReferenceHandle)memberRef.Parent);
        return metadata.StringComparer.Equals(typeRef.Namespace, "System.Reflection")
            && metadata.StringComparer.Equals(typeRef.Name, "AssemblyMetadataAttribute");
    }
}
