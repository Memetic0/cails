using Cails.Core.Bridge.Hosting;
using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.DependencyInjection;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Windowing.Types;
using Cails.Platform.Mock.Hosting;
using Cails.Platform.Mock.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Core.Tests.Bridge;

public sealed class GrpcWireAndProtoCodecTests
{
    [Fact]
    public void ProtoWriterAndReaderRoundTripScalarsNegativesUnicodeBytesSubMessagesAndSkipUnknownFields()
    {
        var w = new ProtoWriter(64);
        w.WriteBoolField(1, true);
        w.WriteInt32Field(2, -424242);
        w.WriteInt64Field(3, -9_000_000_000_000_001L);
        w.WriteFloatField(4, 1.5f);
        w.WriteDoubleField(5, 3.1415926535);
        w.WriteStringField(6, "Hello 🌍 こんにちは 🚀");
        w.WriteBytesField(7, new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
        w.WriteSubMessage(8, sub => sub.WriteStringField(1, "nested-ok"));
        w.WriteStringField(99, "unknown-forward-compat-field");

        var r = new ProtoReader(w.WrittenSpan);
        bool b = false;
        int i32 = 0;
        long i64 = 0;
        float f32 = 0;
        double f64 = 0;
        string s = string.Empty, nested = string.Empty;
        byte[] raw = [];

        while (r.TryReadTag(out var field, out var wireType))
        {
            switch (field)
            {
                case 1: b = r.ReadBool(); break;
                case 2: i32 = r.ReadInt32(); break;
                case 3: i64 = r.ReadInt64(); break;
                case 4: f32 = r.ReadFloat(); break;
                case 5: f64 = r.ReadDouble(); break;
                case 6: s = r.ReadString(); break;
                case 7: raw = r.ReadBytes(); break;
                case 8:
                    var sub = new ProtoReader(r.ReadLengthDelimitedSpan());
                    Assert.True(sub.TryReadTag(out var sf, out _));
                    Assert.Equal(1, sf);
                    nested = sub.ReadString();
                    break;
                default:
                    r.SkipField(wireType);
                    break;
            }
        }

        Assert.True(b);
        Assert.Equal(-424242, i32);
        Assert.Equal(-9_000_000_000_000_001L, i64);
        Assert.Equal(1.5f, f32);
        Assert.Equal(3.1415926535, f64, 9);
        Assert.Equal("Hello 🌍 こんにちは 🚀", s);
        Assert.Equal(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }, raw);
        Assert.Equal("nested-ok", nested);
    }

    [Fact]
    public void FiveByteGrpcFrameAndAllSevenEnvelopeKindsRoundTripCleanly()
    {
        var payload = new ProtoWriter(16);
        payload.WriteStringField(1, "Ada");
        var packed = GrpcFrameCodec.PackDataFrame(payload.WrittenSpan);
        Assert.Equal(GrpcFrameCodec.DataFlag, packed[0]);
        Assert.Equal((uint)payload.WrittenSpan.Length, (uint)((packed[1] << 24) | (packed[2] << 16) | (packed[3] << 8) | packed[4]));
        var (flags, unpacked) = GrpcFrameCodec.UnpackFrame(packed);
        Assert.Equal(GrpcFrameCodec.DataFlag, flags);
        Assert.True(payload.WrittenSpan.SequenceEqual(unpacked.Span));

        var details = new ProtoWriter(16);
        details.WriteStringField(1, "name");
        var envelopes = new[]
        {
            GrpcEnvelopePayload.CreateUnaryCall("w1:1", "/GreetService/GreetAsync", payload.WrittenSpan),
            GrpcEnvelopePayload.CreateStreamCall("w1:2", "/Math/Range", payload.WrittenSpan),
            GrpcEnvelopePayload.CreateUnaryReply("w1:1", payload.WrittenSpan),
            GrpcEnvelopePayload.CreateStreamData("w1:2", 42, payload.WrittenSpan),
            GrpcEnvelopePayload.CreateTrailers("w1:2"),
            GrpcEnvelopePayload.CreateTrailers("w1:3", new GrpcErrorPayload(GrpcStatusCode.InvalidArgument, "EMPTY_NAME", "Name required", "CailsException", details.WrittenMemory)),
            GrpcEnvelopePayload.CreateCancel("w1:4"),
            GrpcEnvelopePayload.CreateNotification("downloads:progress", payload.WrittenSpan, "w1"),
        };

        foreach (var original in envelopes)
        {
            var wire = GrpcEnvelopeCodec.Serialize(original);
            Assert.StartsWith(GrpcEnvelopeCodec.TransportPrefix, wire, StringComparison.Ordinal);
            var decoded = GrpcEnvelopeCodec.Deserialize(wire);

            Assert.Equal(original.Kind, decoded.Kind);
            Assert.Equal(original.Id, decoded.Id);
            Assert.Equal(original.Path, decoded.Path);
            Assert.Equal(original.Seq, decoded.Seq);
            Assert.Equal(original.Scope, decoded.Scope);
            Assert.Equal(original.Error?.Status, decoded.Error?.Status);
            Assert.Equal(original.Error?.Code, decoded.Error?.Code);
            Assert.Equal(original.Error?.Message, decoded.Error?.Message);
            Assert.True(original.UnpackMessageBytes().Span.SequenceEqual(decoded.UnpackMessageBytes().Span));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("gp1:!!!not-base64!!!")]
    [InlineData("gp1:")]
    public void MalformedGrpcEnvelopesAndTruncatedFramesThrowFormatException(string raw)
    {
        Assert.Throws<FormatException>(() => GrpcEnvelopeCodec.Deserialize(raw));
        Assert.Throws<FormatException>(() => GrpcFrameCodec.UnpackFrame(new byte[] { 0x00, 0x00, 0x00 }));
        Assert.Throws<FormatException>(() => GrpcFrameCodec.UnpackFrame(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x09, 0x01 }));
    }

    [Fact]
    public void ProtoReaderRejectsInt32OverflowLengthAndExcessiveNestingDepth()
    {
        // Field 1 (wire type 2 = 0x0A) followed by varint int.MaxValue (0xFF 0xFF 0xFF 0xFF 0x07)
        // at _offset >= 1 previously overflowed signed _offset + count to a negative int.
        byte[] overflowPayload = [0x0A, 0xFF, 0xFF, 0xFF, 0xFF, 0x07];
        Assert.Throws<FormatException>(() =>
        {
            var r = new ProtoReader(overflowPayload);
            Assert.True(r.TryReadTag(out var field, out _));
            Assert.Equal(1, field);
            _ = r.ReadLengthDelimitedSpan();
        });

        // Build 66 nested submessages (exceeding DefaultMaxDepth = 64).
        byte[] nested = [0x08, 0x01];
        for (var i = 0; i < 66; i++)
        {
            var w = new ProtoWriter(nested.Length + 8);
            w.WriteBytesField(1, nested);
            nested = w.ToArray();
        }

        Assert.Throws<FormatException>(() => WalkDepth(new ProtoReader(nested)));
    }

    [Fact]
    public async Task GrpcEnvelopeCodecDeserializeBoundedRejectsOversizedFramesAndBridgeHostSurvivesMalformedFrames()
    {
        var bigPayload = new byte[4096];
        var wire = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("c:1", "/Test/Big", bigPayload));
        Assert.Throws<FormatException>(() => GrpcEnvelopeCodec.DeserializeBounded(wire, maxFrameBytes: 512));

        var builder = CailsApp.CreateBuilder();
        builder.UsePlatform(new MockPlatformHost());
        builder.Services.AddCailsBridge();
        await using var app = builder.Build();
        _ = app.Services.GetRequiredService<IBridgeHost>();

        var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("OverflowTest", InitialUri: new Uri("cails://app/")));
        // Raw gp1 frame wrapping the int.MaxValue length overflow bytes — must be swallowed cleanly without throwing.
        var malicious = "gp1:" + Convert.ToBase64String([0x0A, 0xFF, 0xFF, 0xFF, 0xFF, 0x07]);
        await win.MockWebView.SimulateJsMessageAsync(malicious, new Uri("cails://app/"));
    }

    private static void WalkDepth(ProtoReader reader)
    {
        if (!reader.TryReadTag(out _, out _)) { return; }
        WalkDepth(reader.ReadSubReader());
    }
}
