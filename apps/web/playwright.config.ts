import { defineConfig } from '@playwright/test';

// End-to-end tests run against a live local stack (API + PostgreSQL + Mailpit, see infra/dev/README.md)
// and the Next dev server on https://localhost:3000.
export default defineConfig({
  testDir: './e2e',
  timeout: 120_000,
  expect: { timeout: 15_000 },
  fullyParallel: false,
  workers: 1,
  reporter: [['list']],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'https://localhost:3000',
    ignoreHTTPSErrors: true,
    locale: 'ar',
    timezoneId: 'Asia/Aden',
    trace: 'off',
    screenshot: 'only-on-failure',
  },
});
