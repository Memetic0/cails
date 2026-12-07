using Cails.Platform.Abstractions.Windowing;
using Xunit;

namespace Cails.Platform.Abstractions.Tests.Windowing;

public sealed class FileDropUriParserSecurityTests
{
    [Fact]
    public void RejectsRemoteHostsAndUncPathsWhilePreservingLocalFileUris()
    {
        const string uriList =
            "file:///tmp/local%20file.txt\r\n" +
            "file://localhost/tmp/also-local.txt\r\n" +
            "file://evil.example/share/payload.exe\r\n" +
            "file://192.168.1.5/c$/secret.txt\r\n" +
            "//evil.example/share/raw.txt\r\n" +
            "\\\\evil.example\\share\\raw.txt\r\n";

        var paths = FileDropUriParser.ParseUriList(uriList);
        Assert.Equal(["/tmp/local file.txt", "/tmp/also-local.txt"], paths);
    }
}
