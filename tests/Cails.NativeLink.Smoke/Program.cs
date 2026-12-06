using System.Runtime.InteropServices;
using Cails.Assets.Providers;
using Cails.Assets.Providers.Types;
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

#if CAILS_LINUX
var abi = Cails.Platform.Linux.Interop.LinuxNativeShim.GetAbiVersion();
var ping = Cails.Platform.Linux.Interop.LinuxNativeShim.Ping(42);
if (abi != 100 || ping != (42 ^ 0xCA115))
{
    Console.Error.WriteLine($"Linux native ABI mismatch: abi={abi}, ping={ping}");
    return 1;
}

Console.WriteLine($"NativeAOT Linux static link OK: abi={abi}, ping=0x{ping:X}");
#elif CAILS_MACOS
var abi = Cails.Platform.MacOS.Interop.MacOSNativeShim.GetAbiVersion();
var ping = Cails.Platform.MacOS.Interop.MacOSNativeShim.Ping(42);
if (abi != 100 || ping != (42 ^ 0xCA115))
{
    Console.Error.WriteLine($"macOS native ABI mismatch: abi={abi}, ping={ping}");
    return 1;
}

Console.WriteLine($"NativeAOT macOS static link OK: abi={abi}, ping=0x{ping:X}");
#else
Console.WriteLine($"Native link smoke skipped on {RuntimeInformation.OSDescription}");
#endif

// Verify Roslyn-generated AOT binary Protobuf codecs + gRPC registry + Mediator under PublishAot=true.
var builder = CailsApp.CreateBuilder();
builder.UsePlatform(new MockPlatformHost());
builder.Services.AddCailsBridge(new InMemoryAssetProvider(Array.Empty<KeyValuePair<string, AssetEntry>>()));
builder.AddGeneratedServices();
await using var app = builder.Build();
_ = app.Services.GetRequiredService<IBridgeHost>();

var win = (MockWindowHandle)await app.Windows.CreateMainAsync(new WindowOptions("AotSmoke"));
var callWire = GrpcEnvelopeCodec.Serialize(GrpcEnvelopePayload.CreateUnaryCall("aot-1", "/AotSmokeService/GetPage", []));
await win.MockWebView.SimulateJsMessageAsync(callWire, new Uri("cails://app/"));

var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(3);
while (win.MockWebView.SentMessagesToJs.Count == 0 && DateTimeOffset.UtcNow < deadline)
{
    await Task.Delay(5);
}

if (win.MockWebView.SentMessagesToJs.Count == 0)
{
    Console.Error.WriteLine("NativeAOT generated gRPC service did not respond.");
    return 2;
}

var reply = GrpcEnvelopeCodec.Deserialize(win.MockWebView.SentMessagesToJs[0]);
if (reply.Kind != GrpcWireKind.UnaryReply)
{
    Console.Error.WriteLine($"Unexpected NativeAOT gRPC reply kind: {reply.Kind}");
    return 3;
}

var msgSpan = reply.UnpackMessageBytes().Span;
var reader = new ProtoReader(msgSpan);
if (!reader.TryReadTag(out var outerField, out _) || outerField != 1)
{
    Console.Error.WriteLine("Missing outer field 1 in NativeAOT Protobuf reply.");
    return 4;
}

var pageReader = new ProtoReader(reader.ReadLengthDelimitedSpan());
var total = -1;
while (pageReader.TryReadTag(out var pf, out var pwt))
{
    if (pf == 2) { total = pageReader.ReadInt32(); }
    else { pageReader.SkipField(pwt); }
}

if (total != 1)
{
    Console.Error.WriteLine($"Unexpected NativeAOT Protobuf total={total}");
    return 5;
}

Console.WriteLine("NativeAOT CailsGeneratedProtoCodecs + Binary gRPC + Mediator dispatch OK");
return 0;
