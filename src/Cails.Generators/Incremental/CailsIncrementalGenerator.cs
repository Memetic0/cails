using Microsoft.CodeAnalysis;

namespace Cails.Generators.Incremental;

/// <summary>
/// Incremental Roslyn source generator scaffold for Cails AOT dispatchers and TypeScript bindings (Phase 4).
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class CailsIncrementalGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Phase 4 implements syntax/semantic extraction, AOT dispatcher generation, and TypeScript emission.
    }
}
