import type { CailsRuntimeClient } from "../client/rpc-client.ts";
import type { CallOptions } from "../types/wire.ts";
import type {
  FileDropPayload,
  MessageOptions,
  OpenFileOptions,
  SaveFileOptions,
  ScreenDetails,
  SystemThemeName,
  WindowBounds,
} from "./types.ts";

export function createDesktopApis(getClient: () => CailsRuntimeClient) {
  const Window = {
    setTitle(title: string, options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "SetTitle", [title], options);
    },
    minimize(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "Minimize", [], options);
    },
    maximize(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "Maximize", [], options);
    },
    restore(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "Restore", [], options);
    },
    fullscreen(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "Fullscreen", [], options);
    },
    setBounds(bounds: WindowBounds, options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "SetBounds", [bounds], options);
    },
    center(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "Center", [], options);
    },
    setAlwaysOnTop(alwaysOnTop: boolean, options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "SetAlwaysOnTop", [alwaysOnTop], options);
    },
    close(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "Close", [], options);
    },
    startDrag(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.window", "StartDrag", [], options);
    },
  };

  const Dialog = {
    openFile(opts?: OpenFileOptions, options?: CallOptions): Promise<string[]> {
      return getClient().call<string[]>("__cails.dialog", "OpenFile", opts ? [opts] : [], options);
    },
    saveFile(opts?: SaveFileOptions, options?: CallOptions): Promise<string | null> {
      return getClient().call<string | null>("__cails.dialog", "SaveFile", opts ? [opts] : [], options);
    },
    message(opts: MessageOptions, options?: CallOptions): Promise<boolean> {
      return getClient().call<boolean>("__cails.dialog", "Message", [opts], options);
    },
  };

  const Clipboard = {
    readText(options?: CallOptions): Promise<string | null> {
      return getClient().call<string | null>("__cails.clipboard", "GetText", [], options);
    },
    writeText(text: string, options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.clipboard", "SetText", [text], options);
    },
    clear(options?: CallOptions): Promise<void> {
      return getClient().call<void>("__cails.clipboard", "Clear", [], options);
    },
  };

  const Screen = {
    getAll(options?: CallOptions): Promise<ScreenDetails[]> {
      return getClient().call<ScreenDetails[]>("__cails.screen", "GetAll", [], options);
    },
    getPrimary(options?: CallOptions): Promise<ScreenDetails> {
      return getClient().call<ScreenDetails>("__cails.screen", "GetPrimary", [], options);
    },
  };

  const Theme = {
    getSystem(options?: CallOptions): Promise<SystemThemeName> {
      return getClient().call<SystemThemeName>("__cails.screen", "GetTheme", [], options);
    },
    onChange(handler: (theme: SystemThemeName) => void): () => void {
      return getClient().events.on<{ theme: SystemThemeName }>("cails:theme-changed", (e) => handler(e.theme));
    },
  };

  function onFileDrop(handler: (payload: FileDropPayload) => void): () => void {
    return getClient().events.on<FileDropPayload>("cails:file-drop", handler);
  }

  return { Window, Dialog, Clipboard, Screen, Theme, onFileDrop };
}
