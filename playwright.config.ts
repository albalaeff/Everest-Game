import { defineConfig, devices } from "@playwright/test";

/** Headless Chromium has no GPU, and newer builds refuse WebGL in software unless asked: the
 * pictures' stories need it drawn. */
export const chromium = { args: ["--enable-unsafe-swiftshader"] };

export const BASE_URL = "http://localhost:4173";

/** Without a GPU, each frame is drawn in software and read back on the page's main thread, at a
 * cost that grows with its layers and pixels, and every step of a story waits for one: on CI's two
 * cores, a PC's frame of the 2D slope on High took a third of a second and a tap five seconds
 * (#154). So the stories draw on Low, as the device keeps it, but for the picture's own
 * (e2e/slope.spec.ts). And they climb in a clear sky (#272): a climb's weather turns from its
 * seed, and a story would meet a storm by chance. */
const LOW_GRAPHICS = {
  cookies: [],
  origins: [
    {
      origin: BASE_URL,
      localStorage: [
        { name: "everest.graphics", value: "low" },
        { name: "everest.weather", value: "clear" },
      ],
    },
  ],
};

/** The stories run against the build, as the preview publishes it. */
export const BUILD_SERVER = {
  command: "npm run build && npm run preview -- --strictPort",
  url: BASE_URL,
  reuseExistingServer: !process.env.CI,
};

/**
 * The 3D game's stories, `e2e/*3d.spec.ts`: the game being made now, and the only one CI checks.
 * A PC's for now (the phones' come with #318). The 2D game's stories stay in `e2e/` and run with
 * `npm run e2e:2d` (playwright.2d.config.ts), on request only.
 */
export default defineConfig({
  testDir: "e2e",
  testMatch: "**/*3d.spec.ts",
  forbidOnly: Boolean(process.env.CI),
  reporter: "list",
  // A headless browser draws WebGL in software, on a core or two of its own: more browsers at once
  // than this starve each other of frames, and a tap that waits for a stable frame times out.
  workers: 2,
  timeout: 60_000,
  use: {
    baseURL: BASE_URL,
    storageState: LOW_GRAPHICS,
  },
  webServer: [BUILD_SERVER],
  projects: [{ name: "pc", use: { ...devices["Desktop Chrome"], launchOptions: chromium } }],
});
