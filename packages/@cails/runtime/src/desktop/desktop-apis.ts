import type { CailsRuntimeClient } from "../client/grpc-client.ts";
import { ProtoReader } from "../protobuf/proto-reader.ts";
import { ProtoWriter } from "../protobuf/proto-writer.ts";
import type { CallOptions } from "../types/wire.ts";
import type {
  FileFilter,
  FileDropPayload,
  MessageOptions,
  OpenFileOptions,
  SaveFileOptions,
  ScreenDetails,
  SystemThemeName,
  WindowBounds,
} from "./types.ts";

const EMPTY = new Uint8Array(0);
const decodeVoid = (): void => undefined;

function encodeString(value: string): Uint8Array {
  return new ProtoWriter(32).writeStringField(1, value).finish();
}

function decodeNullableString(r: ProtoReader): string | null {
  let out: string | null = null;
  let tag = r.nextTag();
  while (tag) {
    if (tag[0] === 1) { out = r.readString(); } else { r.skipField(tag[1]); }
    tag = r.nextTag();
  }
  return out;
}

function decodeBool(r: ProtoReader): boolean {
  let out = false;
  let tag = r.nextTag();
  while (tag) {
    if (tag[0] === 1) { out = r.readBool(); } else { r.skipField(tag[1]); }
    tag = r.nextTag();
  }
  return out;
}

function decodeBounds(r: ProtoReader): WindowBounds {
  let x = 0, y = 0, width = 0, height = 0;
  let tag = r.nextTag();
  while (tag) {
    switch (tag[0]) {
      case 1: x = r.readInt32(); break;
      case 2: y = r.readInt32(); break;
      case 3: width = r.readInt32(); break;
      case 4: height = r.readInt32(); break;
      default: r.skipField(tag[1]); break;
    }
    tag = r.nextTag();
  }
  return { x, y, width, height };
}

function decodeScreen(r: ProtoReader): ScreenDetails {
  let id = "";
  let bounds: WindowBounds = { x: 0, y: 0, width: 0, height: 0 };
  let workArea: WindowBounds = { x: 0, y: 0, width: 0, height: 0 };
  let scaleFactor = 1;
  let isPrimary = false;
  let tag = r.nextTag();
  while (tag) {
    switch (tag[0]) {
      case 1: id = r.readString(); break;
      case 2: bounds = decodeBounds(r.readSubReader()); break;
      case 3: workArea = decodeBounds(r.readSubReader()); break;
      case 4: scaleFactor = r.readDouble(); break;
      case 5: isPrimary = r.readBool(); break;
      default: r.skipField(tag[1]); break;
    }
    tag = r.nextTag();
  }
  return { id, bounds, workArea, scaleFactor, isPrimary };
}

function writeFilter(w: ProtoWriter, f: FileFilter): void {
  w.writeStringField(1, f.name);
  for (const ext of f.extensions) { w.writeStringField(2, ext); }
}

export function createDesktopApis(getClient: () => CailsRuntimeClient) {
  const Window = {
    setTitle: (title: string, options?: CallOptions) => getClient().unary("/__cails.window/SetTitle", encodeString(title), decodeVoid, options),
    minimize: (options?: CallOptions) => getClient().unary("/__cails.window/Minimize", EMPTY, decodeVoid, options),
    maximize: (options?: CallOptions) => getClient().unary("/__cails.window/Maximize", EMPTY, decodeVoid, options),
    restore: (options?: CallOptions) => getClient().unary("/__cails.window/Restore", EMPTY, decodeVoid, options),
    fullscreen: (options?: CallOptions) => getClient().unary("/__cails.window/Fullscreen", EMPTY, decodeVoid, options),
    setBounds: (b: WindowBounds, options?: CallOptions) => {
      const w = new ProtoWriter(32).writeInt32Field(1, b.x).writeInt32Field(2, b.y).writeInt32Field(3, b.width).writeInt32Field(4, b.height);
      return getClient().unary("/__cails.window/SetBounds", w.finish(), decodeVoid, options);
    },
    center: (options?: CallOptions) => getClient().unary("/__cails.window/Center", EMPTY, decodeVoid, options),
    setAlwaysOnTop: (onTop: boolean, options?: CallOptions) =>
      getClient().unary("/__cails.window/SetAlwaysOnTop", new ProtoWriter(8).writeBoolField(1, onTop).finish(), decodeVoid, options),
    close: (options?: CallOptions) => getClient().unary("/__cails.window/Close", EMPTY, decodeVoid, options),
    startDrag: (options?: CallOptions) => getClient().unary("/__cails.window/StartDrag", EMPTY, decodeVoid, options),
  };

  const Dialog = {
    openFile(opts?: OpenFileOptions, options?: CallOptions): Promise<string[]> {
      const w = new ProtoWriter(64);
      if (opts?.title) { w.writeStringField(1, opts.title); }
      if (opts?.defaultDirectory) { w.writeStringField(2, opts.defaultDirectory); }
      if (opts?.allowMultiple) { w.writeBoolField(3, true); }
      if (opts?.selectDirectories) { w.writeBoolField(4, true); }
      if (opts?.filters) { for (const f of opts.filters) { w.writeSubMessage(5, (sub) => writeFilter(sub, f)); } }
      return getClient().unary("/__cails.dialog/OpenFile", w.finish(), (r) => {
        const list: string[] = [];
        let tag = r.nextTag();
        while (tag) { if (tag[0] === 1) { list.push(r.readString()); } else { r.skipField(tag[1]); } tag = r.nextTag(); }
        return list;
      }, options);
    },
    saveFile(opts?: SaveFileOptions, options?: CallOptions): Promise<string | null> {
      const w = new ProtoWriter(64);
      if (opts?.title) { w.writeStringField(1, opts.title); }
      if (opts?.defaultDirectory) { w.writeStringField(2, opts.defaultDirectory); }
      if (opts?.defaultFileName) { w.writeStringField(3, opts.defaultFileName); }
      if (opts?.filters) { for (const f of opts.filters) { w.writeSubMessage(4, (sub) => writeFilter(sub, f)); } }
      return getClient().unary("/__cails.dialog/SaveFile", w.finish(), decodeNullableString, options);
    },
    message(opts: MessageOptions, options?: CallOptions): Promise<boolean> {
      const w = new ProtoWriter(64).writeStringField(1, opts.title).writeStringField(2, opts.message);
      if (opts.kind !== undefined) { w.writeInt32Field(3, opts.kind); }
      if (opts.buttons !== undefined) { w.writeInt32Field(4, opts.buttons); }
      return getClient().unary("/__cails.dialog/Message", w.finish(), decodeBool, options);
    },
  };

  const Clipboard = {
    readText: (options?: CallOptions) => getClient().unary("/__cails.clipboard/GetText", EMPTY, decodeNullableString, options),
    writeText: (text: string, options?: CallOptions) => getClient().unary("/__cails.clipboard/SetText", encodeString(text), decodeVoid, options),
    clear: (options?: CallOptions) => getClient().unary("/__cails.clipboard/Clear", EMPTY, decodeVoid, options),
  };

  const Screen = {
    getAll: (options?: CallOptions) => getClient().unary("/__cails.screen/GetAll", EMPTY, (r) => {
      const list: ScreenDetails[] = [];
      let tag = r.nextTag();
      while (tag) { if (tag[0] === 1) { list.push(decodeScreen(r.readSubReader())); } else { r.skipField(tag[1]); } tag = r.nextTag(); }
      return list;
    }, options),
    getPrimary: (options?: CallOptions) => getClient().unary("/__cails.screen/GetPrimary", EMPTY, decodeScreen, options),
  };

  const Theme = {
    getSystem: (options?: CallOptions) => getClient().unary<SystemThemeName>(
      "/__cails.screen/GetTheme", EMPTY, (r) => (decodeNullableString(r) === "dark" ? "dark" : "light"), options),
    onChange(handler: (theme: SystemThemeName) => void): () => void {
      return getClient().mediator.subscribe<SystemThemeName>(
        "cails:theme-changed",
        (r) => (decodeNullableString(r) === "dark" ? "dark" : "light"),
        handler);
    },
  };

  function onFileDrop(handler: (payload: FileDropPayload) => void): () => void {
    return getClient().mediator.subscribe<FileDropPayload>(
      "cails:file-drop",
      (r) => {
        const paths: string[] = [];
        let x = 0, y = 0;
        let tag = r.nextTag();
        while (tag) {
          switch (tag[0]) {
            case 1: paths.push(r.readString()); break;
            case 2: x = r.readDouble(); break;
            case 3: y = r.readDouble(); break;
            default: r.skipField(tag[1]); break;
          }
          tag = r.nextTag();
        }
        return { paths, x, y };
      },
      handler);
  }

  return { Window, Dialog, Clipboard, Screen, Theme, onFileDrop };
}
