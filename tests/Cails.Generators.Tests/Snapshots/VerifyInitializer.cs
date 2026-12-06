using System.Runtime.CompilerServices;

namespace Cails.Generators.Tests.Snapshots;

internal static class VerifyInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        VerifySourceGenerators.Initialize();
    }
}
