import { defineConfig, devices } from '@playwright/test';

/**
 * Browser end-to-end tests against a RUNNING stack (the Docker compose stack on :8080 by default, or ng serve + the API).
 *   E2E_BASE_URL   where the site is (default http://localhost:8080)
 *   E2E_PASSWORD   the Auth:DevSeedPassword / AUTH_DEV_SEED_PASSWORD of that stack (it runs in Development)
 * The sign-in limit is 10 per minute per address, so global setup signs each persona in once and the tests reuse the session.
 */
export default defineConfig({
  testDir: './e2e',
  testMatch: '**/*.e2e.ts',
  globalSetup: './e2e/global-setup.ts',
  fullyParallel: false,
  workers: 1,
  retries: process.env['CI'] ? 1 : 0,
  timeout: 45_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:8080',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
});
