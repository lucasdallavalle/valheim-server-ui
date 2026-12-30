import { defineConfig } from '@playwright/test'

const url = 'http://127.0.0.1:18149'

export default defineConfig({
  testDir: './e2e/tests',
  testMatch: '14-dalinha.spec.ts',
  workers: 1,
  timeout: 60_000,
  expect: { timeout: 12_000 },
  use: {
    baseURL: url,
    launchOptions: { executablePath: process.env.PW_CHROMIUM },
  },
  webServer: {
    command: 'npm run preview -- --host 127.0.0.1 --port 18149 --strictPort',
    url,
  },
})
