export interface WindowBounds {
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

export interface FileFilter {
  readonly name: string;
  readonly extensions: readonly string[];
}

export interface OpenFileOptions {
  readonly title?: string;
  readonly defaultDirectory?: string;
  readonly allowMultiple?: boolean;
  readonly selectDirectories?: boolean;
  readonly filters?: readonly FileFilter[];
}

export interface SaveFileOptions {
  readonly title?: string;
  readonly defaultDirectory?: string;
  readonly defaultFileName?: string;
  readonly filters?: readonly FileFilter[];
}

export type MessageKind = 0 | 1 | 2 | 3;
export type MessageButtons = 0 | 1 | 2;

export interface MessageOptions {
  readonly title: string;
  readonly message: string;
  readonly kind?: MessageKind;
  readonly buttons?: MessageButtons;
}

export interface ScreenDetails {
  readonly id: string;
  readonly bounds: WindowBounds;
  readonly workArea: WindowBounds;
  readonly scaleFactor: number;
  readonly isPrimary: boolean;
}

export interface FileDropPayload {
  readonly paths: readonly string[];
  readonly x: number;
  readonly y: number;
}

export type SystemThemeName = "dark" | "light";
