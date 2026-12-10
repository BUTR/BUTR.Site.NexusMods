import { defineConfig } from 'vitest/config';
import type { Plugin } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import { tanstackRouter } from '@tanstack/router-plugin/vite';
import { fileURLToPath } from 'node:url';
import { readFileSync } from 'node:fs';
import { isAbsolute, normalize, relative } from 'node:path';

// Set VITE_BASE only when serving the app under a sub-path.
const base = process.env.VITE_BASE ?? '/';

// .NET runtime published by BUTR.Site.NexusMods.WasmTools with WasmBundlerFriendlyBootConfig.
const wasmToolsDir = fileURLToPath(new URL('./wasm', import.meta.url));

// Emscripten's own lookup of the native wasm; never reached because dotnet.runtime.js supplies
// instantiateWasm, but Vite would still emit a second copy of the file for it.
const nativeWasmLookup = "new URL('dotnet.native.wasm', import.meta.url).href";

const nodeBuiltins = new Set(['fs', 'node:module', 'process', 'url']);
const nodeBuiltinStub = '\0dotnet-node-builtin';

function inWasmToolsDir(id: string): string | null {
  const file = normalize(id.split('?')[0]);
  const rel = relative(wasmToolsDir, file);
  return rel.startsWith('..') || isAbsolute(rel) ? null : file;
}

// dotnet.js imports each .wasm for its URL; a data URL puts the whole runtime in the worker chunk.
function inlineDotnetWasm(): Plugin {
  return {
    name: 'inline-dotnet-wasm',
    enforce: 'pre',
    // The loader imports Node builtins only on its Node code path; never loaded in a browser.
    resolveId(source, importer) {
      if (!importer || !inWasmToolsDir(importer)) return null;
      return nodeBuiltins.has(source) ? nodeBuiltinStub : null;
    },
    load(id) {
      if (id === nodeBuiltinStub) return 'export default {};';
      const file = inWasmToolsDir(id);
      if (file?.endsWith('.wasm'))
        return `export default "data:application/wasm;base64,${readFileSync(file).toString('base64')}";`;
      // WasmTools does not publish the .map files these comments point at.
      if (file?.endsWith('.js'))
        return readFileSync(file, 'utf8').replace(/\/\/# sourceMappingURL=\S+/, '');
      return null;
    },
    transform(code, id) {
      const file = inWasmToolsDir(id);
      if (!file?.endsWith('.js')) return null;
      // Runtime-resolved imports are intentional.
      let out = code.replaceAll('import(/*! webpackIgnore: true */', 'import(/* @vite-ignore */');
      if (file.endsWith('dotnet.native.js')) {
        if (!out.includes(nativeWasmLookup))
          this.error(
            `dotnet.native.js no longer contains ${nativeWasmLookup}; update vite.config.ts`,
          );
        out = out.replace(nativeWasmLookup, "'dotnet.native.wasm'");
      }
      return { code: out, map: null };
    },
  };
}

export default defineConfig({
  base,
  plugins: [
    tanstackRouter({ target: 'react', autoCodeSplitting: true }),
    react(),
    tailwindcss(),
    inlineDotnetWasm(),
  ],
  worker: {
    format: 'es',
    plugins: () => [inlineDotnetWasm()],
    // One file: also inlines the runtime's Node-only dynamic imports, which never run in a browser.
    rolldownOptions: { output: { codeSplitting: false } },
  },
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
      '@wasmtools': wasmToolsDir,
    },
  },
  build: {
    target: 'es2022',
    sourcemap: true,
  },
  test: {
    globals: true,
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    // Unit tests live under src; e2e/ is Playwright, run via `pnpm e2e`.
    include: ['src/**/*.{test,spec}.{ts,tsx}'],
  },
});
