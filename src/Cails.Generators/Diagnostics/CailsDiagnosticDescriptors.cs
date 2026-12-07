using Microsoft.CodeAnalysis;

namespace Cails.Generators.Diagnostics;

internal static class CailsDiagnosticDescriptors
{
    public const string Category = "Cails.Bindings";

    public static readonly DiagnosticDescriptor UnsupportedType = new(
        id: "CAILS001",
        title: "Unsupported Cails bridge type",
        messageFormat: "Type '{0}' is not supported on Cails service method '{1}.{2}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Cails service parameters and return types must be JSON-serializable primitives, DTOs, enums, byte buffers, or supported collections.");

    public static readonly DiagnosticDescriptor OverloadCollision = new(
        id: "CAILS002",
        title: "Cails service method name collision",
        messageFormat: "Exposed method name '{0}' is duplicated on Cails service '{1}'; apply [CailsMethod(\"...\")] with a unique name or [CailsIgnore]",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "JavaScript does not support method overloading by signature; each exposed method on a Cails service must have a unique wire name.");

    public static readonly DiagnosticDescriptor StreamingOrBlockingWarning = new(
        id: "CAILS003",
        title: "Missing CancellationToken or blocking call on Cails service method",
        messageFormat: "Cails service method '{0}.{1}' {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "IAsyncEnumerable<T> streaming methods should accept a trailing CancellationToken, and synchronous methods should avoid blocking calls.");

    public static readonly DiagnosticDescriptor CancellationTokenPosition = new(
        id: "CAILS004",
        title: "CancellationToken must be trailing",
        messageFormat: "CancellationToken parameter '{0}' on '{1}.{2}' must appear after all wire-serialized parameters",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Place CancellationToken as the trailing parameter so generated TypeScript bindings map positional arguments cleanly.");

    public static readonly DiagnosticDescriptor InvalidFieldTag = new(
        id: "CAILS005",
        title: "Invalid or duplicate CailsField protobuf tag",
        messageFormat: "Invalid or duplicate [CailsField({0})] tag on '{1}.{2}': {3}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[CailsField] field numbers must be unique positive protobuf field numbers outside reserved ranges (19000-19999, >536870911, and 1001-1999 for method parameters).");

    public static readonly DiagnosticDescriptor DtoNameCollision = new(
        id: "CAILS006",
        title: "DTO TypeScript name collision",
        messageFormat: "DTO type '{0}' collides with '{1}' on TypeScript name '{2}'; disambiguated as '{3}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Two distinct C# DTO types in different namespaces share the same simple name; the second type was disambiguated with its namespace prefix.");

    public static DiagnosticDescriptor Resolve(string id) => id switch
    {
        "CAILS001" => UnsupportedType,
        "CAILS002" => OverloadCollision,
        "CAILS003" => StreamingOrBlockingWarning,
        "CAILS004" => CancellationTokenPosition,
        "CAILS005" => InvalidFieldTag,
        "CAILS006" => DtoNameCollision,
        _ => UnsupportedType,
    };
}
