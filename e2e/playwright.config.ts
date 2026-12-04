import { defineConfig, devices } from '@playwright/test'

const WEB = 'http://localhost:4173'

/**
 * Runs against the real thing: PostgreSQL and the API from its Docker image
 * (`docker compose --profile full up -d --build`), and the production build of the web app.
 */
export default defineConfig({
  testDir: './tests',
  // Tests share one database; each picks free slots on its own, but they run one after another to stay readable.
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: { baseURL: WEB, trace: 'retain-on-failure', screenshot: 'only-on-failure' },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: {
    command: 'npm --prefix ../web run build && npm --prefix ../web run preview -- --port 4173 --strictPort',
    env: { VITE_API_URL: process.env.E2E_API_URL ?? 'http://localhost:5080' },
    url: WEB,
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
})
