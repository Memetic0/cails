using Cails.Assets.Types;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Hosting;
using Xunit;

namespace Cails.Architecture.Tests.Boundaries;

public sealed class DependencyBoundaryTests
{
    [Fact]
    public void CoreAndAssetsHaveNoReferencesToPlatformBackends()
    {
        var forbidden = new[]
        {
            "Cails.Platform.Windows",
            "Cails.Platform.MacOS",
            "Cails.Platform.Linux",
            "Cails.Platform.Mock",
        };

        var assemblies = new[] { typeof(CailsApp).Assembly, typeof(AssetSchemeDefaults).Assembly };
        foreach (var asm in assemblies)
        {
            var referenced = asm.GetReferencedAssemblies().Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var bad in forbidden)
            {
                Assert.DoesNotContain(bad, referenced);
            }
        }
    }

    [Fact]
    public void AbstractionsHasZeroExternalPackageOrCailsReferences()
    {
        var referenced = typeof(IPlatformHost).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToArray();

        Assert.All(referenced, name =>
            Assert.True(
                name.StartsWith("System.", StringComparison.Ordinal) || name == "System" || name == "netstandard",
                $"Unexpected external dependency '{name}' in Cails.Platform.Abstractions."));
    }
}
