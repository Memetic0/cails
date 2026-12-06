using Cails.Core.Bridge.Protobuf;
using Cails.Platform.Abstractions.Dialogs.Types;

namespace Cails.Core.Desktop;

/// <summary>
/// Hand-written AOT binary Protobuf decoders for built-in Cails desktop dialog option messages.
/// </summary>
public static class DesktopDialogProtoCodecs
{
    /// <summary>Decodes <see cref="OpenFileDialogOptions"/>.</summary>
    public static OpenFileDialogOptions DecodeOpenFileOptions(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        string? title = null, dir = null;
        bool multi = false, dirs = false;
        List<FileDialogFilter>? filters = null;
        while (r.TryReadTag(out var f, out var wt))
        {
            switch (f)
            {
                case 1: title = r.ReadString(); break;
                case 2: dir = r.ReadString(); break;
                case 3: multi = r.ReadBool(); break;
                case 4: dirs = r.ReadBool(); break;
                case 5: (filters ??= []).Add(DecodeFilter(r.ReadLengthDelimitedSpan())); break;
                default: r.SkipField(wt); break;
            }
        }

        return new OpenFileDialogOptions(title, dir, multi, dirs, filters);
    }

    /// <summary>Decodes <see cref="SaveFileDialogOptions"/>.</summary>
    public static SaveFileDialogOptions DecodeSaveFileOptions(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        string? title = null, dir = null, fileName = null;
        List<FileDialogFilter>? filters = null;
        while (r.TryReadTag(out var f, out var wt))
        {
            switch (f)
            {
                case 1: title = r.ReadString(); break;
                case 2: dir = r.ReadString(); break;
                case 3: fileName = r.ReadString(); break;
                case 4: (filters ??= []).Add(DecodeFilter(r.ReadLengthDelimitedSpan())); break;
                default: r.SkipField(wt); break;
            }
        }

        return new SaveFileDialogOptions(title, dir, fileName, filters);
    }

    /// <summary>Decodes <see cref="MessageDialogOptions"/>.</summary>
    public static MessageDialogOptions DecodeMessageOptions(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        string title = "Cails", msg = string.Empty;
        var kind = MessageDialogKind.Info;
        var buttons = MessageDialogButtons.Ok;
        while (r.TryReadTag(out var f, out var wt))
        {
            switch (f)
            {
                case 1: title = r.ReadString(); break;
                case 2: msg = r.ReadString(); break;
                case 3: kind = (MessageDialogKind)r.ReadInt32(); break;
                case 4: buttons = (MessageDialogButtons)r.ReadInt32(); break;
                default: r.SkipField(wt); break;
            }
        }

        return new MessageDialogOptions(title, msg, kind, buttons);
    }

    private static FileDialogFilter DecodeFilter(ReadOnlySpan<byte> data)
    {
        var r = new ProtoReader(data);
        var name = string.Empty;
        var exts = new List<string>();
        while (r.TryReadTag(out var f, out var wt))
        {
            switch (f)
            {
                case 1: name = r.ReadString(); break;
                case 2: exts.Add(r.ReadString()); break;
                default: r.SkipField(wt); break;
            }
        }

        return new FileDialogFilter(name, exts);
    }
}
