// Pictures of today's 3D game at the Godot test's benchmark places, and where its eyes were
// (#393), so the Godot test can be looked at from the very same spot and compared. Run from the
// repository's root, with the game's dev server up (`npx vite --port 5173`):
//   node godot/tools/capture-views.mjs [http://localhost:5173] [pictures folder]
// Writes godot/level/views.json (the camera at each place: position, rotation, field of view) and
// a PNG per place of what the player sees, without the game's HUD. The places are those of
// godot/src/Core/Places.cs: keep the two lists the same.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

import { chromium } from "playwright";

const here = dirname(fileURLToPath(import.meta.url));
const base = process.argv[2] ?? "http://localhost:5173";
const pictures = process.argv[3] ?? join(here, "..", "results", "today");
const executablePath = existsSync("/opt/pw-browsers/chromium")
  ? "/opt/pw-browsers/chromium"
  : undefined;
const only = (process.env.PLACES ?? "").split(",").filter((name) => name.length > 0);

/** name, along the route (m), hour, yaw from the trail's way (left), pitch (up). */
const PLACES = [
  ["base-camp-night", 6, 22.0, 0.0, -0.05],
  ["moraine-dawn", 16, 6.75, 0.0, 0.0],
  ["popcorn-wall", 80, 10.0, 0.0, 0.1],
  ["first-crevasse", 52, 11.0, 0.0, -0.25],
  ["popcorn-field", 135, 12.0, 0.4, 0.05],
  ["maze-by-day", 230, 13.0, 0.0, -0.1],
  ["slot", 280, 14.5, 0.0, 0.0],
  ["big-crevasse", 330, 15.5, 0.0, -0.15],
  ["looking-down", 345, 12.0, 0.0, -1.2],
  ["up-the-valley", 154, 9.0, 0.0, 0.12],
  ["prints-ahead", 137, 8.5, 0.0, -0.6],
  ["prints-behind", 140, 8.5, Math.PI, -0.55],
].filter(([name]) => only.length === 0 || only.includes(name));

const browser = await chromium.launch({
  executablePath,
  args: ["--enable-unsafe-swiftshader", "--use-angle=swiftshader", "--ignore-gpu-blocklist"],
});
const page = await (await browser.newContext({ viewport: { width: 960, height: 540 } })).newPage();
page.on("pageerror", (error) => console.error("page:", error.message));
await page.goto(`${base}/reference/browser.html?3d&god`);
await page.getByRole("button", { name: "I understand" }).click();
await page.locator("#start").getByRole("button", { name: "Alone", exact: true }).click();
await page.getByRole("button", { name: "Climb" }).click();
await page.getByRole("button", { name: "Next: the gear check" }).click();
for (const box of await page.getByRole("checkbox").all()) {
  if (!(await box.isChecked())) {
    await box.check();
  }
}
await page.getByRole("button", { name: "Set off" }).click();
const frames = () =>
  page.evaluate(() => Number(document.querySelector("#slope")?.dataset.frames ?? 0));
await page.waitForFunction(
  () => Number(document.querySelector("#slope")?.dataset.frames ?? 0) > 2,
  null,
  {
    timeout: 240000,
  },
);
await page.evaluate(async () => {
  const { IcefallScene } = await import("/src/rendering3d/icefall-scene.ts");
  const draw = IcefallScene.prototype.draw;
  IcefallScene.prototype.draw = function (...args) {
    window.zzScene = this;
    return draw.apply(this, args);
  };
  window.everest.god.immortal(true);
  window.everest.god.weather("clear");
});
await page.waitForFunction(() => window.zzScene !== undefined, null, { timeout: 120000 });

mkdirSync(pictures, { recursive: true });
// The places not asked for this time keep the views they had.
const file = join(here, "..", "level", "views.json");
const views = existsSync(file) ? JSON.parse(readFileSync(file, "utf8")).views : {};
for (const [name, along, hour, yaw, pitch] of PLACES) {
  const clock = `${String(Math.floor(hour)).padStart(2, "0")}:${String(Math.round((hour % 1) * 60)).padStart(2, "0")}`;
  await page.evaluate(
    ({ along, clock }) => {
      const { god } = window.everest;
      god.teleport(along);
      god.hour(clock);
      god.calm();
    },
    { along, clock },
  );
  // A few frames for the climber to stand there and the light to catch up, then the head turned.
  let start = await frames();
  while ((await frames()) < start + 4) {
    await page.waitForTimeout(250);
  }
  await page.evaluate(
    ({ along, yaw, pitch }) => {
      const scene = window.zzScene;
      const point = scene.world.physics.terrain.point(along);
      window.everest.look(scene.trail.heading(point.x) + yaw, pitch);
    },
    { along, yaw, pitch },
  );
  start = await frames();
  while ((await frames()) < start + 3) {
    await page.waitForTimeout(250);
  }
  const shot = await page.evaluate(() => {
    const scene = window.zzScene;
    const { camera, renderer } = scene;
    renderer.render(scene.scene, camera);
    return {
      png: renderer.domElement.toDataURL("image/png"),
      position: camera.getWorldPosition(camera.position.clone()).toArray(),
      rotation: camera.getWorldQuaternion(camera.quaternion.clone()).toArray(),
      fov: camera.fov,
    };
  });
  writeFileSync(join(pictures, `${name}.png`), Buffer.from(shot.png.split(",")[1], "base64"));
  views[name] = {
    position: shot.position.map((value) => +value.toFixed(4)),
    rotation: shot.rotation.map((value) => +value.toFixed(6)),
    fov: +shot.fov.toFixed(3),
  };
  console.log(name, JSON.stringify(views[name]));
}
await browser.close();
writeFileSync(
  file,
  `${JSON.stringify({ note: "Where today's 3D game has the eyes at each benchmark place (capture-views.mjs, #393): position, rotation (x, y, z, w), vertical field of view.", views }, null, 1)}\n`,
);
