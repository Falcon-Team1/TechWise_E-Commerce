import { defineConfig, devices } from '@playwright/test';

/**
 * Browser end-to-end coverage for the electronics journeys. The API and the Vite dev server are
 * started automatically; an already-running pair is reused so a developer can watch the run.
 *
 * Non-electronics journeys are not part of this suite because live non-electronics products are
 * DATA-BLOCKED; the Phase 10 report records that as PARTIAL.
 */
export default defineConfig({
  testDir: './e2e',
  globalSetup: './e2e/global-setup.ts',
  timeout: 90_000,
  expect: { timeout: 15_000 },
  fullyParallel: false,
  workers: 1,
  retries: 0,
  reporter: [['list', { printSteps: false }], ['html', { open: 'never', outputFolder: 'e2e-report' }]],
  use: {
    baseURL: 'http://localhost:5173',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
  webServer: [
    {
      command: 'dotnet run --project ../backend/src/TechWise.Api --launch-profile http --no-build',
      url: 'http://localhost:5080/api/v1/system/health',
      reuseExistingServer: true,
      timeout: 120_000,
    },
    {
      command: 'npm run dev',
      url: 'http://localhost:5173',
      reuseExistingServer: true,
      timeout: 120_000,
    },
  ],
});
