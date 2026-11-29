import { defineConfig, devices } from "@playwright/test";

import base, { BUILD_SERVER, chromium } from "./playwright.config";

/**
 * The 2D game's stories: every story in `e2e/` but the 3D game's, on a PC and on each phone, with
 * the room server for the rooms' (e2e/room.spec.ts). CI no longer runs them: the game is made in
 * 3D now. `npm run e2e:2d` runs them, for a change to what both games share.
 */
export default defineConfig({
  ...base,
  testMatch: "**/*.spec.ts",
  testIgnore: "**/*3d.spec.ts",
  webServer: [
    BUILD_SERVER,
    {
      // The rooms' climbs in a clear sky too (#272).
      command: "npm run room -- --var WEATHER:clear",
      url: "http://localhost:8787",
      reuseExistingServer: !process.env.CI,
    },
  ],
  projects: [
    { name: "pc", use: { ...devices["Desktop Chrome"], launchOptions: chromium } },
    { name: "android", use: { ...devices["Pixel 7"], launchOptions: chromium } },
    { name: "iphone", use: { ...devices["iPhone 15"] } },
  ],
});
