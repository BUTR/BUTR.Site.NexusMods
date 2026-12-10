import { defineConfig, devices } from '@playwright/test';

// E2E runs against the dev server in demo mode (the local request resolver in src/api/demo), so no
// backend is required.
export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  retries: 0,
  use: {
    baseURL: 'http://localhost:5199',
    trace: 'on-first-retry',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: {
    command: 'pnpm dev --port 5199',
    url: 'http://localhost:5199',
    reuseExistingServer: true,
    timeout: 60_000,
    // Specs navigate to root paths, so a sub-path VITE_BASE must not leak in.
    env: { VITE_BASE: '/' },
  },
});
