import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  fullyParallel: true,
  // Kept low: several tests now trigger real Foundry/Claude calls when Foundry credentials
  // are configured locally, and hammering the API with many parallel workers is slow/costly.
  workers: 3,
  use: {
    baseURL: 'http://localhost:4200',
    trace: 'on-first-retry',
    channel: 'chrome',
    actionTimeout: 15_000,
  },
  expect: {
    timeout: 15_000,
  },
  webServer: [
    {
      command: 'dotnet run --project ../backend/IceBreaker.Api',
      url: 'http://localhost:5256/api/contexts',
      reuseExistingServer: !process.env['CI'],
      timeout: 60_000,
    },
    {
      command: 'npx ng serve --proxy-config proxy.conf.json',
      cwd: '../frontend',
      url: 'http://localhost:4200',
      reuseExistingServer: !process.env['CI'],
      timeout: 60_000,
    },
  ],
});
