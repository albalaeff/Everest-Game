import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";

import { WALKING, along, choice, climberScreen, readTheDisclaimer, setOffChecked } from "./climb";

/**
 * The Icefall in 3D, through the climber's own eyes (#311): with `?3d` in the address the climb
 * alone is drawn in three dimensions, on the same simulation, and walked with the same keys. A
 * PC's for now: the phones' sticks and drags come with their own issue.
 */

test.beforeEach(({ hasTouch }) => {
  test.skip(hasTouch, "the 3D picture is a PC's until the phones' issue");
});

// A small screen, which a machine with no graphics card draws sooner.
test.use({ viewport: { width: 640, height: 360 } });

/** A machine with no graphics card draws the whole glacier in software: seconds a frame. */
const DRAWN = { timeout: 120_000 };

/** What the 3D picture says it drew, in `#slope`'s data attributes. */
async function drawn(page: Page): Promise<Record<string, string | undefined>> {
  return page.evaluate(() => {
    const { view, frames, triangles, facing } =
      document.querySelector<HTMLElement>("#slope")?.dataset ?? {};
    return { view, frames, triangles, facing };
  });
}

/** Opens the game on a new climb alone in 3D, and waits for the level to be built and drawn. */
async function openTheIcefallIn3d(page: Page): Promise<void> {
  await readTheDisclaimer(page, "/?3d");
  await choice(page, "Alone").click();
  await climberScreen(page).getByRole("button", { name: "Climb" }).click();
  await setOffChecked(page);
  await expect.poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN).toBeGreaterThan(2);
}

test.describe("the Icefall in 3D", () => {
  test.setTimeout(240_000);

  test("is drawn in three dimensions, within a laptop's budget of triangles", async ({ page }) => {
    await openTheIcefallIn3d(page);
    const picture = await drawn(page);
    expect(picture.view).toBe("3d");
    expect(Number(picture.triangles)).toBeGreaterThan(200_000);
    expect(Number(picture.triangles)).toBeLessThan(900_000);
    // The middle of the screen is the glacier ahead, not an empty canvas.
    const [red = 0, green = 0, blue = 0] = await page.evaluate(() =>
      window.everest.pixelAt(320, 250),
    );
    expect(red + green + blue).toBeGreaterThan(0);
  });

  test("walks up the route on a push forward, and back down it on a push back", async ({
    page,
  }) => {
    await openTheIcefallIn3d(page);
    const start = await along(page, "player");
    await page.keyboard.down("KeyW");
    await expect.poll(() => along(page, "player"), WALKING).toBeGreaterThan(start + 1);
    await page.keyboard.up("KeyW");
    const ahead = await along(page, "player");
    await page.keyboard.down("KeyS");
    await expect.poll(() => along(page, "player"), WALKING).toBeLessThan(ahead - 0.5);
    await page.keyboard.up("KeyS");
  });

  test("goes into a camp's tent through its door in first person, sits in it under the tent's panel, opens the door for the stove, and comes out (#314)", async ({
    page,
  }) => {
    await readTheDisclaimer(page, "/?3d&god");
    await choice(page, "Alone").click();
    await climberScreen(page).getByRole("button", { name: "Climb" }).click();
    await setOffChecked(page);
    await page.waitForFunction(() => "everest" in window && window.everest.god !== undefined);
    await expect
      .poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN)
      .toBeGreaterThan(2);
    // A step from the door of Base Camp's nearer tent, 8.25 m along the ground
    // (content/route/icefall.json).
    await page.evaluate(() => window.everest.god?.teleport(8.9));
    await expect.poll(() => along(page, "player"), DRAWN).toBeLessThan(10);
    // At the door, the tent's key takes them in, as on the 2D slope; the door's button shows
    // only once they turn to it.
    await page.keyboard.press("KeyT");
    // The way in is the picture's: the panel opens once they sit inside, over the 3D tent.
    const slope = page.locator("#slope");
    await expect(slope).toHaveAttribute("data-passage", "inside", DRAWN);
    const tent = page.getByRole("dialog", { name: "Your tent" });
    await expect(tent).toBeVisible(DRAWN);
    await expect(page.locator("#tent")).toHaveAttribute("data-view", "3d");
    // The stove: the door opens for its fumes while it burns, and falls to after.
    const melt = tent.locator('[data-chore="melt"]');
    await melt.dispatchEvent("click");
    await expect(slope).toHaveAttribute("data-door", "1.00", DRAWN);
    await melt.dispatchEvent("click");
    await expect(slope).toHaveAttribute("data-door", "0.00", DRAWN);
    await tent.getByRole("button", { name: "Leave the tent" }).dispatchEvent("click");
    await expect(slope).toHaveAttribute("data-passage", "outside", DRAWN);
    await expect(tent).toBeHidden(DRAWN);
  });

  test("takes a device out into the climber's hand, its own screen over the model's glass, and presses its buttons under the mouse (#326)", async ({
    page,
  }) => {
    await openTheIcefallIn3d(page);
    const devices = page.locator("#devices");
    // G takes out the device used last, the radio at first, and holds it up in front of the eyes.
    await page.keyboard.press("KeyG");
    await expect(devices).toHaveAttribute("data-view", "3d");
    const radio = devices.locator('.device[data-device="radio"] .device__body');
    await expect(radio).toHaveAttribute("data-placed", "yes", DRAWN);
    await expect(radio.locator(".device__drawing")).toBeHidden();
    const held = await radio.boundingBox();
    expect(held).not.toBeNull();
    // On the screen, held up in front of the eyes, a little right of the middle.
    expect(held?.x ?? -1).toBeGreaterThan(320);
    expect((held?.x ?? 0) + (held?.width ?? 1000)).toBeLessThan(640);
    expect(held?.height ?? 0).toBeGreaterThan(60);
    await expect
      .poll(() => page.evaluate(() => window.everest.hand("player").device))
      .toBe("radio");
    // Two devices on, the weather meter: its ► pressed with the mouse where the model's is, on
    // the screen laid over the model's glass, steps it to the next reading.
    await page.keyboard.press("ArrowRight");
    await page.keyboard.press("ArrowRight");
    const meter = devices.locator('.device[data-device="wind"]');
    await expect(meter.locator(".device__body")).toHaveAttribute("data-placed", "yes", DRAWN);
    const screen = meter.locator(".device__screen");
    await expect(screen).toHaveAttribute("data-screen", "wind");
    await meter.locator('[data-press="right"]').click();
    await expect(screen).not.toHaveAttribute("data-screen", "wind");
    // G again puts it back where it's carried.
    await page.keyboard.press("KeyG");
    await expect(devices).toBeHidden();
    await expect.poll(() => page.evaluate(() => window.everest.hand("player").device)).toBeNull();
  });

  test("turns the head with the keys to the sides, and the climber stays where they are", async ({
    page,
  }) => {
    await openTheIcefallIn3d(page);
    const start = await along(page, "player");
    const before = (await drawn(page)).facing;
    await page.keyboard.down("KeyA");
    await expect.poll(async () => (await drawn(page)).facing, DRAWN).not.toBe(before);
    await page.keyboard.up("KeyA");
    expect(await along(page, "player")).toBeCloseTo(start, 1);
  });
});
