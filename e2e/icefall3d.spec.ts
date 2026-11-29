import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";

import {
  WALKING,
  along,
  choice,
  climberScreen,
  readTheDisclaimer,
  seen,
  setOffChecked,
} from "./climb";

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
  test("clips the jumar and the carabiner onto the fixed line by hand, slides the jumar up it, and lowers down a step of ice through the figure-8 (#329)", async ({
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
    const slope = page.locator("#slope");
    // No gust slips them off the step's lip while the story looks.
    await page.evaluate(() => window.everest.god?.calm());
    // On the approach's rope, both cowstails on it (content/route/icefall.json): the jumar and
    // the carabiner are on the line.
    await page.evaluate(() => window.everest.god?.teleport(26));
    await expect(slope).toHaveAttribute("data-rope", "rope rope", DRAWN);
    // Unclipped, the right hand takes the jumar back to the harness.
    await page.keyboard.press("KeyE");
    await expect(slope).toHaveAttribute("data-rope", "harness rope", DRAWN);
    // Clipped again, the hand takes it back onto the rope. A machine drawing in software draws
    // a frame every few seconds, so the story looks at where things end up, not on the way.
    await page.keyboard.press("KeyE");
    await expect.poll(async () => (await seen(page, "player"))?.first, DRAWN).toBe("approach");
    await expect(slope).toHaveAttribute("data-rope", "rope rope", DRAWN);
    // The jumar held, the right hand slides it up the line.
    await page.keyboard.down("Space");
    await expect(slope).toHaveAttribute("data-hands", "free jumar", DRAWN);
    await expect(slope).toHaveAttribute("data-rope", "hand rope", DRAWN);
    await page.keyboard.up("Space");
    // A step back from the lip of the Popcorn's step of ice, where standing doesn't slip them,
    // looking down the route, a push forward walks them to the lip and lowers them down its
    // rope: the figure-8 on, the left hand on the rope above, the right braking.
    await page.evaluate(() => window.everest.god?.teleport(89.4));
    await page.evaluate(() => window.everest.look?.(Math.PI, -0.5));
    // Space held, as on any fixed line, the jumar slides along with them to the lip. Let go
    // as soon as they're on the rope down it, they stay there on the face, still lowering: the
    // whole step takes a frame or two of a machine drawing in software.
    await page.keyboard.down("Space");
    await page.keyboard.down("KeyW");
    await expect
      .poll(async () => (await seen(page, "player"))?.lowering, { ...DRAWN, intervals: [50] })
      .toBe(true);
    await page.keyboard.up("KeyW");
    await page.keyboard.up("Space");
    await expect
      .poll(
        () =>
          page.evaluate(() => {
            const { hands, rope } = document.querySelector<HTMLElement>("#slope")?.dataset ?? {};
            return `${hands ?? ""} / ${rope ?? ""}`;
          }),
        DRAWN,
      )
      .toBe("above brake / harness rope");
  });
});
