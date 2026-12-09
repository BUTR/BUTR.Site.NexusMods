// .NET side: src/BUTR.Site.NexusMods.WasmTools. Its bundle is published into src/frontend/wasm via:
//   dotnet publish src/BUTR.Site.NexusMods.WasmTools -c Release
//   cp .../publish/wwwroot/_framework/* src/frontend/wasm/

import { WasmLocalizationClient } from './wasmSidecar';

export interface LocalizationString {
  key: string;
  original: string;
  translation: string;
}

export interface ParserString {
  assembly: string;
  text: string;
}

export interface EditorString {
  assembly: string;
  text: string;
  location: string;
}

export interface LocalizationClient {
  parseLocalizations(file: File): Promise<LocalizationString[]>;
  parseAllStrings(file: File): Promise<ParserString[]>;
  extractEditableStrings(file: File): Promise<EditorString[]>;
  applyStringEdits(file: File, edits: EditorString[]): Promise<Uint8Array>;
}

let client: LocalizationClient | null = null;

export function getLocalizationClient(): LocalizationClient {
  if (!client) client = new WasmLocalizationClient();
  return client;
}
