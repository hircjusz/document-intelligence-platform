import { defineConfig, devices } from '@playwright/test';

// End-to-end test of the panel against the running platform (Stage 1 task 10 "done when").
// Needs the stack with the app profile (API on http://localhost:8080, Development auth) and a
// build made for it:
//   docker compose --profile app up -d --build
//   VITE_AUTH_MODE=development VITE_API_BASE_URL=http://localhost:8080 npm run build
//   npm run e2e
// The preview server runs on port 5173, the origin the API allows through CORS in Development.
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:5173';

export default defineConfig({
  testDir: './e2e',
  timeout: 240_000,
  expect: { timeout: 10_000 },
  retries: 0,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: process.env.E2E_BASE_URL
    ? undefined
    : {
        command: 'npx vite preview --strictPort --port 5173',
        url: baseURL,
        reuseExistingServer: !process.env.CI,
      },
});
