// Runs off the main thread so assembly parsing/rewriting never blocks the UI. The first message
// (init) starts loading the runtime; subsequent ones are method calls answered by id.

import { dotnet } from '@wasmtools/dotnet.js';

interface InitMsg {
  init: true;
}

interface CallMsg {
  id: number;
  method: string;
  args: unknown[];
}

interface Reply {
  id: number;
  ok: boolean;
  result?: unknown;
  error?: string;
}

type WasmExports = Record<string, (...args: unknown[]) => unknown>;

const ctx = self as unknown as {
  postMessage(msg: Reply): void;
  onmessage: ((e: MessageEvent<InitMsg | CallMsg>) => void) | null;
};

let exportsPromise: Promise<WasmExports> | null = null;

function load(): Promise<WasmExports> {
  exportsPromise ??= (async () => {
    const runtime = await dotnet.create();
    const assembly = runtime.getConfig().mainAssemblyName ?? 'BUTR.Site.NexusMods.WasmTools';
    const exports = (await runtime.getAssemblyExports(assembly)) as {
      BUTR: { Site: { NexusMods: { WasmTools: { Exports: WasmExports } } } };
    };
    return exports.BUTR.Site.NexusMods.WasmTools.Exports;
  })();
  return exportsPromise;
}

ctx.onmessage = (e: MessageEvent<InitMsg | CallMsg>) => {
  const data = e.data;
  if ('init' in data) {
    // Kick off loading immediately; failures surface on the first call.
    load().catch(() => undefined);
    return;
  }
  void (async () => {
    try {
      const exports = await load();
      const fn = exports[data.method];
      if (typeof fn !== 'function') throw new Error(`unknown export ${data.method}`);
      const result = await fn(...data.args);
      ctx.postMessage({ id: data.id, ok: true, result });
    } catch (err) {
      ctx.postMessage({
        id: data.id,
        ok: false,
        error: err instanceof Error ? err.message : String(err),
      });
    }
  })();
};
