using System.Reflection;
using System.Xml.Linq;
using Cails.Architecture.Tests.Helpers;
using Cails.Assets.Types;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Hosting;
using Cails.Platform.Mock.Hosting;
using Xunit;

namespace Cails.Architecture.Tests.Standards;

public sealed class MsBuildStandardsTests
{
    [Fact]
    public void NoProjectContainsInlinePackageVersions()
    {
        var root = RepositoryLocator.FindRoot();
        foreach (var csproj in Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories))
        {
            var doc = XDocument.Load(csproj);
            var inlineVersions = doc.Descendants("PackageReference")
                .Where(e => e.Attribute("Version") is not null || e.Element("Version") is not null)
                .ToList();

            Assert.True(
                inlineVersions.Count == 0,
                $"Project '{Path.GetRelativePath(root, csproj)}' contains inline Version on PackageReference.");
        }
    }

    [Fact]
    public void NoProjectOrBuildPropsOverridesWarningsAsErrors()
    {
        var root = RepositoryLocator.FindRoot();
        var msbuildFiles = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Concat([
                Path.Combine(root, "Directory.Build.props"),
                Path.Combine(root, "Directory.Build.targets"),
            ]);

        foreach (var file in msbuildFiles)
        {
            var doc = XDocument.Load(file);
            Assert.Empty(doc.Descendants("WarningsNotAsErrors"));
            Assert.DoesNotContain(
                doc.Descendants("TreatWarningsAsErrors"),
                e => string.Equals(e.Value, "false", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void DirectoryBuildPropsEnablesModernDotNetLibraryStandards()
    {
        var root = RepositoryLocator.FindRoot();
        var doc = XDocument.Load(Path.Combine(root, "Directory.Build.props"));

        Assert.Contains(doc.Descendants("UseArtifactsOutput"), e => string.Equals(e.Value, "true", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(doc.Descendants("Deterministic"), e => string.Equals(e.Value, "true", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(doc.Descendants("PackageReference"), e => e.Attribute("Include")?.Value == "Microsoft.CodeAnalysis.BannedApiAnalyzers");
        Assert.True(File.Exists(Path.Combine(root, "BannedSymbols.txt")));
    }

    [Fact]
    public void AllowUnsafeBlocksOnlyEnabledOnNativePlatformProjects()
    {
        var root = RepositoryLocator.FindRoot();
        var allowedUnsafe = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Cails.Platform.Windows.csproj",
            "Cails.Platform.MacOS.csproj",
            "Cails.Platform.Linux.csproj",
        };

        foreach (var csproj in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            var doc = XDocument.Load(csproj);
            var unsafeEnabled = doc.Descendants("AllowUnsafeBlocks")
                .Any(e => string.Equals(e.Value, "true", StringComparison.OrdinalIgnoreCase));

            var fileName = Path.GetFileName(csproj);
            if (!allowedUnsafe.Contains(fileName))
            {
                Assert.False(unsafeEnabled, $"Project '{fileName}' must not enable AllowUnsafeBlocks.");
            }
        }
    }

    [Fact]
    public void RuntimeLibrariesAreMarkedTrimmableForAot()
    {
        var runtimeAssemblies = new[]
        {
            typeof(IPlatformHost).Assembly,
            typeof(CailsApp).Assembly,
            typeof(AssetSchemeDefaults).Assembly,
            typeof(MockPlatformHost).Assembly,
        };

        foreach (var asm in runtimeAssemblies)
        {
            var isTrimmable = asm.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Any(a => a.Key == "IsTrimmable" && string.Equals(a.Value, "True", StringComparison.OrdinalIgnoreCase));

            Assert.True(isTrimmable, $"Runtime assembly '{asm.GetName().Name}' must have IsTrimmable/IsAotCompatible metadata.");
        }
    }

    [Fact]
    public void CiWorkflowCoversAllThreeOperatingSystemsAndCoverage()
    {
        var root = RepositoryLocator.FindRoot();
        var ciPath = Path.Combine(root, ".github", "workflows", "ci.yml");
        Assert.True(File.Exists(ciPath), "Missing .github/workflows/ci.yml");

        var yaml = File.ReadAllText(ciPath);
        Assert.Contains("ubuntu-24.04", yaml, StringComparison.Ordinal);
        Assert.Contains("macos-14", yaml, StringComparison.Ordinal);
        Assert.Contains("windows-latest", yaml, StringComparison.Ordinal);
        Assert.Contains("libwebkit2gtk-4.1-dev", yaml, StringComparison.Ordinal);
        Assert.Contains("XPlat Code Coverage", yaml, StringComparison.Ordinal);
        Assert.Contains("dotnet restore Cails.sln --locked-mode", yaml, StringComparison.Ordinal);
    }
}
