import { defineConfig, devices } from "@playwright/test";

const port = process.env.PLAYWRIGHT_PORT ?? "3110";
if (!/^[0-9]+$/.test(port)) throw new Error("PLAYWRIGHT_PORT must be numeric.");
const baseURL = `http://127.0.0.1:${port}`;
const offlineApi = process.env.PLAYWRIGHT_OFFLINE_API === "1";
const configuredApi = process.env.PLATFORM_API_URL;
const fixturePort = String(Number(port) + 1);
const fixtureOrigin = `http://127.0.0.1:${fixturePort}`;

const appServer = {
  command: `npx next dev --hostname 127.0.0.1 --port ${port}`,
  url: `${baseURL}/console`,
  env: { PLATFORM_API_URL: offlineApi ? "" : configuredApi || fixtureOrigin },
  reuseExistingServer: false,
  timeout: 120_000
};


export default defineConfig({
  testDir: "./e2e",
  fullyParallel: true,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 1 : 0,
  workers: process.env.CI ? 2 : undefined,
  reporter: "list",
  use: {
    baseURL,
    trace: "retain-on-failure",
    ...devices["Desktop Chrome"],
    browserName: "chromium"
  },
  projects: [
    { name: "desktop-chromium", testIgnore: /mobile\.spec\.ts/, use: { ...devices["Desktop Chrome"] } },
    { name: "mobile-chromium", testMatch: /mobile\.spec\.ts/, use: {
      browserName: "chromium", viewport: { width: 390, height: 844 }, deviceScaleFactor: 3,
      isMobile: true, hasTouch: true
    } }
  ],
  webServer: offlineApi || configuredApi ? appServer : [
    {
      command: "node e2e/api-fixture.mjs",
      url: `${fixtureOrigin}/health/live`,
      env: { PLAYWRIGHT_API_PORT: fixturePort },
      reuseExistingServer: false
    },
    appServer
  ]
});
