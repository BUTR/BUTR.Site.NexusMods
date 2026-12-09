// The part of the .NET runtime loader (wasm/dotnet.js, aliased in vite.config.ts) that the worker uses.
declare module '@wasmtools/dotnet.js' {
  interface DotnetRuntime {
    getConfig(): { mainAssemblyName?: string };
    getAssemblyExports(assemblyName: string): Promise<unknown>;
  }

  export const dotnet: { create(): Promise<DotnetRuntime> };
}
