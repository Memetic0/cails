using Cails.Core.Bridge.Protobuf;
using Cails.Core.Desktop.Types;
using Cails.Core.Mediator;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Desktop;

/// <summary>
/// Hand-written AOT binary Protobuf codecs for built-in Cails desktop gRPC services and notifications.
/// </summary>
public static class DesktopProtoCodecs
{
    /// <summary>Encodes a single string field at tag 1.</summary>
    public static byte[] EncodeString(string value)
    {
        var w = new ProtoWriter(64);
        w.WriteStringField(1, value);
        return w.ToArray();
    }

    /// <summary>Decodes a single string field at tag 1.</summary>
    public static string DecodeString(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        var val = string.Empty;
        while (r.TryReadTag(out var f, out var wt))
        {
            if (f == 1) { val = r.ReadString(); }
            else { r.SkipField(wt); }
        }

        return val;
    }

    /// <summary>Encodes a nullable string (tag 1 present only when non-null).</summary>
    public static byte[] EncodeNullableString(string? value) => value is null ? [] : EncodeString(value);

    /// <summary>Encodes a single boolean field at tag 1.</summary>
    public static byte[] EncodeBool(bool value)
    {
        var w = new ProtoWriter(8);
        w.WriteBoolField(1, value);
        return w.ToArray();
    }

    /// <summary>Decodes a single boolean field at tag 1.</summary>
    public static bool DecodeBool(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        var val = false;
        while (r.TryReadTag(out var f, out var wt))
        {
            if (f == 1) { val = r.ReadBool(); }
            else { r.SkipField(wt); }
        }

        return val;
    }

    /// <summary>Encodes a repeated string list at tag 1.</summary>
    public static byte[] EncodeStringList(IReadOnlyList<string> values)
    {
        var w = new ProtoWriter(128);
        foreach (var item in values) { w.WriteStringField(1, item); }
        return w.ToArray();
    }

    /// <summary>Decodes <see cref="WindowBounds"/> (x=1, y=2, width=3, height=4).</summary>
    public static WindowBounds DecodeBounds(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        int x = 0, y = 0, w = 800, h = 600;
        while (r.TryReadTag(out var f, out var wt))
        {
            switch (f)
            {
                case 1: x = r.ReadInt32(); break;
                case 2: y = r.ReadInt32(); break;
                case 3: w = r.ReadInt32(); break;
                case 4: h = r.ReadInt32(); break;
                default: r.SkipField(wt); break;
            }
        }

        return new WindowBounds(x, y, w, h);
    }

    /// <summary>Writes <see cref="WindowBounds"/> fields into <paramref name="w"/>.</summary>
    public static void WriteBounds(ProtoWriter w, WindowBounds b)
    {
        w.WriteInt32Field(1, b.X);
        w.WriteInt32Field(2, b.Y);
        w.WriteInt32Field(3, b.Width);
        w.WriteInt32Field(4, b.Height);
    }

    /// <summary>Writes <see cref="ScreenInfo"/> fields into <paramref name="w"/>.</summary>
    public static void WriteScreen(ProtoWriter w, ScreenInfo s)
    {
        w.WriteStringField(1, s.Id);
        w.WriteSubMessage(2, sub => WriteBounds(sub, s.Bounds));
        w.WriteSubMessage(3, sub => WriteBounds(sub, s.WorkArea));
        w.WriteDoubleField(4, s.ScaleFactor);
        w.WriteBoolField(5, s.IsPrimary);
    }

    /// <summary>Creates the Mediator binary Protobuf codec for <see cref="FileDropWirePayload"/> (<c>cails:file-drop</c>).</summary>
    public static INotificationProtoCodec CreateFileDropCodec() => new DelegateNotificationProtoCodec<FileDropWirePayload>(
        "cails:file-drop",
        static (w, p) => { foreach (var path in p.Paths) { w.WriteStringField(1, path); } w.WriteDoubleField(2, p.X); w.WriteDoubleField(3, p.Y); },
        static data =>
        {
            var r = new ProtoReader(data.Span);
            var paths = new List<string>();
            double x = 0, y = 0;
            while (r.TryReadTag(out var f, out var wt))
            {
                switch (f) { case 1: paths.Add(r.ReadString()); break; case 2: x = r.ReadDouble(); break; case 3: y = r.ReadDouble(); break; default: r.SkipField(wt); break; }
            }

            return new FileDropWirePayload(paths, x, y);
        });

    /// <summary>Creates the Mediator binary Protobuf codec for <see cref="ThemeWirePayload"/> (<c>cails:theme-changed</c>).</summary>
    public static INotificationProtoCodec CreateThemeCodec() => new DelegateNotificationProtoCodec<ThemeWirePayload>(
        "cails:theme-changed",
        static (w, p) => w.WriteStringField(1, p.Theme),
        static data => new ThemeWirePayload(DecodeString(data.Span)));
}
