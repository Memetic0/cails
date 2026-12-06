using Cails.Assets.Mime;
using Xunit;

namespace Cails.Assets.Tests.Mime;

public sealed class MimeTypeRegistryTests
{
    [Fact]
    public void RegistryCoversAtLeastSixtyWebFormats()
    {
        Assert.True(MimeTypeRegistry.RegisteredCount >= 60, $"Expected >= 60 MIME entries, got {MimeTypeRegistry.RegisteredCount}.");
    }

    [Theory]
    [InlineData("/index.html", "text/html; charset=utf-8")]
    [InlineData("/styles/app.css", "text/css; charset=utf-8")]
    [InlineData("/assets/main.mjs", "text/javascript; charset=utf-8")]
    [InlineData("/assets/app.js", "text/javascript; charset=utf-8")]
    [InlineData("/data/config.json", "application/json; charset=utf-8")]
    [InlineData("/engine.wasm", "application/wasm")]
    [InlineData("/logo.svg", "image/svg+xml")]
    [InlineData("/fonts/inter.woff2", "font/woff2")]
    [InlineData("/media/clip.mp4", "video/mp4")]
    [InlineData("/media/song.opus", "audio/opus")]
    [InlineData("/unknown.xyz123", "application/octet-stream")]
    public void ResolveReturnsExactMimeAndCharsetForStandardWebAssets(string path, string expected)
    {
        Assert.Equal(expected, MimeTypeRegistry.Default.Resolve(path));
    }
}
