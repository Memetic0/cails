; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CAILS001 | Cails.Bindings | Error | Unsupported parameter or return type in a Cails service method
CAILS002 | Cails.Bindings | Error | Overloaded Cails service method name collision without distinct CailsMethod alias
CAILS003 | Cails.Bindings | Warning | Streaming method missing CancellationToken or blocking synchronous signature detected
CAILS004 | Cails.Bindings | Error | CancellationToken parameter must appear after all wire-serialized parameters
CAILS005 | Cails.Bindings | Error | Invalid, reserved, or duplicate CailsField protobuf tag number
CAILS006 | Cails.Bindings | Warning | Cross-namespace DTO simple-name collision disambiguated with namespace prefix
