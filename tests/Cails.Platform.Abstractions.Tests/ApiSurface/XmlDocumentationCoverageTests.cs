using System.Reflection;
using System.Xml.Linq;
using Cails.Platform.Abstractions.Hosting;
using Xunit;

namespace Cails.Platform.Abstractions.Tests.ApiSurface;

public sealed class XmlDocumentationCoverageTests
{
    [Fact]
    public void AllPublicSymbolsInAbstractionsHaveXmlDocumentation()
    {
        var asm = typeof(IPlatformHost).Assembly;
        var xmlPath = Path.ChangeExtension(asm.Location, ".xml");
        Assert.True(File.Exists(xmlPath), $"Expected generated XML documentation file at '{xmlPath}'.");

        var doc = XDocument.Load(xmlPath);
        var documentedMembers = doc.Descendants("member")
            .Where(m => !string.IsNullOrWhiteSpace(m.Element("summary")?.Value))
            .Select(m => m.Attribute("name")?.Value)
            .Where(n => n is not null)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var type in asm.GetExportedTypes())
        {
            Assert.True(documentedMembers.Contains($"T:{type.FullName}"), $"Missing XML <summary> for public type '{type.FullName}'.");

            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                Assert.True(documentedMembers.Contains($"P:{type.FullName}.{prop.Name}"), $"Missing XML <summary> for property '{type.FullName}.{prop.Name}'.");
            }

            foreach (var ev in type.GetEvents(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                Assert.True(documentedMembers.Contains($"E:{type.FullName}.{ev.Name}"), $"Missing XML <summary> for event '{type.FullName}.{ev.Name}'.");
            }

            if (type.IsEnum)
            {
                foreach (var name in Enum.GetNames(type))
                {
                    Assert.True(documentedMembers.Contains($"F:{type.FullName}.{name}"), $"Missing XML <summary> for enum member '{type.FullName}.{name}'.");
                }
            }
        }
    }
}
