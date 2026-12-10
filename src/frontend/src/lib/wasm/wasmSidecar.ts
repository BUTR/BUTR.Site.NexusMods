// Main-thread side of the .NET wasm sidecar. The worker (wasmWorker.ts) is spawned lazily on the
// first call, so pages that never use the Localization tools never pay the wasm load cost.

import type {
  EditorString,
  LocalizationClient,
  LocalizationString,
  ParserString,
} from './localizationClient';

interface Reply {
  id: number;
  ok: boolean;
  result?: unknown;
  error?: string;
}

let worker: Worker | null = null;
let nextId = 1;
const pending = new Map<number, { resolve: (v: unknown) => void; reject: (e: Error) => void }>();

function getWorker(): Worker {
  if (!worker) {
    worker = new Worker(new URL('./wasmWorker.ts', import.meta.url), { type: 'module' });
    worker.postMessage({ init: true });
    worker.onmessage = (e: MessageEvent<Reply>) => {
      const p = pending.get(e.data.id);
      if (!p) return;
      pending.delete(e.data.id);
      if (e.data.ok) p.resolve(e.data.result);
      else p.reject(new Error(e.data.error ?? 'wasm sidecar call failed'));
    };
    worker.onerror = (e) => {
      const error = new Error(e.message || 'wasm sidecar worker crashed');
      for (const p of pending.values()) p.reject(error);
      pending.clear();
    };
  }
  return worker;
}

function call<T>(method: string, args: unknown[], transfer: Transferable[] = []): Promise<T> {
  const w = getWorker();
  const id = nextId++;
  return new Promise<T>((resolve, reject) => {
    pending.set(id, { resolve: resolve as (v: unknown) => void, reject });
    w.postMessage({ id, method, args }, transfer);
  });
}

async function fileBytes(file: File): Promise<Uint8Array> {
  return new Uint8Array(await file.arrayBuffer());
}

export class WasmLocalizationClient implements LocalizationClient {
  async parseLocalizations(file: File): Promise<LocalizationString[]> {
    const bytes = await fileBytes(file);
    const json = await call<string>('ParseLocalizations', [bytes], [bytes.buffer]);
    return JSON.parse(json) as LocalizationString[];
  }

  async parseAllStrings(file: File): Promise<ParserString[]> {
    const bytes = await fileBytes(file);
    const json = await call<string>('ParseAllStrings', [bytes], [bytes.buffer]);
    return JSON.parse(json) as ParserString[];
  }

  async extractEditableStrings(file: File): Promise<EditorString[]> {
    const bytes = await fileBytes(file);
    const json = await call<string>('ExtractEditableStrings', [bytes], [bytes.buffer]);
    return JSON.parse(json) as EditorString[];
  }

  async applyStringEdits(file: File, edits: EditorString[]): Promise<Uint8Array> {
    const bytes = await fileBytes(file);
    return await call<Uint8Array>(
      'ApplyStringEdits',
      [bytes, JSON.stringify(edits)],
      [bytes.buffer],
    );
  }
}
