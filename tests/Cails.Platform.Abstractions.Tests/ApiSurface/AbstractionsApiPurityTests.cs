using System.Reflection;
using Cails.Platform.Abstractions.Hosting;
using Xunit;

namespace Cails.Platform.Abstractions.Tests.ApiSurface;

public sealed class AbstractionsApiPurityTests
{
    [Fact]
    public void NoOsSpecificTypesLeakIntoAbstractionsPublicApi()
    {
        var forbiddenTokens = new[] { "Win32", "HWND", "AppKit", "Cocoa", "NSWindow", "WKWebView", "Gtk", "WebKit", "ComWrappers" };
        var publicTypes = typeof(IPlatformHost).Assembly.GetExportedTypes();

        Assert.NotEmpty(publicTypes);
        foreach (var type in publicTypes)
        {
            foreach (var token in forbiddenTokens)
            {
                Assert.DoesNotContain(token, type.FullName!, StringComparison.OrdinalIgnoreCase);
            }

            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                foreach (var token in forbiddenTokens)
                {
                    Assert.DoesNotContain(token, member.Name, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
