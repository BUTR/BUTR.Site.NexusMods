import { defineConfig } from 'orval';

// Generates a typed TanStack Query client from the committed OpenAPI document the C# NSwag client
// also consumes. Regenerate with `pnpm api:generate` after the backend spec is refreshed.
export default defineConfig({
  butr: {
    input: {
      target: '../BUTR.Site.NexusMods.Server.json',
      override: {
        // Nullable-array query params become `type: "array"` with `explode: true` so the fetch
        // client emits repeated keys (?ids=a&ids=b) instead of comma-joining.
        transformer: './orval/nullable-array-query-transformer.cjs',
      },
    },
    output: {
      mode: 'tags-split',
      target: './src/api/generated',
      schemas: './src/api/generated/model',
      client: 'react-query',
      httpClient: 'fetch',
      clean: true,
      formatter: 'prettier',
      override: {
        mutator: {
          path: './src/api/http.ts',
          name: 'apiFetch',
        },
        query: {
          useInfinite: false,
          signal: true,
        },
      },
    },
  },
});
