using System.Text.Json;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Xunit;

namespace Cails.Core.Tests.Bridge;

public sealed class WireFrameCodecTests
{
    private static JsonElement ParseJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void ReflectionSerializationIsDisabledAndAllSevenFrameTypesRoundTripCleanly()
    {
        Assert.False(JsonSerializer.IsReflectionEnabledByDefault);

        var frames = new[]
        {
            WireFramePayload.CreateCall("w1:1", "GreetService", "GreetAsync", ParseJson("""[{"name":"Ada"}]""")),
            WireFramePayload.CreateReply("w1:1", ParseJson("""{"greeting":"Hello, Ada!"}""")),
            WireFramePayload.CreateError("w1:2", new WireErrorPayload("EMPTY_NAME", "Name required", "CailsException", ParseJson("""{"field":"name"}"""))),
            WireFramePayload.CreateCancel("w1:3"),
            WireFramePayload.CreateStreamChunk("w1:4", 42, ParseJson("""{"n":42}""")),
            WireFramePayload.CreateStreamEnd("w1:4"),
            WireFramePayload.CreateStreamEnd("w1:5", new WireErrorPayload("CANCELLED", "Stopped")),
            WireFramePayload.CreateEvent("downloads:progress", ParseJson("""{"pct":75}"""), "w1"),
        };

        foreach (var original in frames)
        {
            var json = WireFrameCodec.Serialize(original);
            var decoded = WireFrameCodec.Deserialize(json);

            Assert.Equal(original.Version, decoded.Version);
            Assert.Equal(original.Kind, decoded.Kind);
            Assert.Equal(original.Id, decoded.Id);
            Assert.Equal(original.Service, decoded.Service);
            Assert.Equal(original.Method, decoded.Method);
            Assert.Equal(original.Ok, decoded.Ok);
            Assert.Equal(original.Seq, decoded.Seq);
            Assert.Equal(original.Name, decoded.Name);
            Assert.Equal(original.Scope, decoded.Scope);
            Assert.Equal(original.Error?.Code, decoded.Error?.Code);
            Assert.Equal(original.Error?.Msg, decoded.Error?.Msg);
        }
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"v":2,"t":"cancel","id":"1"}""")]
    [InlineData("""{"v":1,"t":"unknown","id":"1"}""")]
    [InlineData("""{"v":1,"t":"call","id":"1"}""")]
    public void MalformedFramesThrowFormatException(string rawJson)
    {
        Assert.Throws<FormatException>(() => WireFrameCodec.Deserialize(rawJson));
    }
}
