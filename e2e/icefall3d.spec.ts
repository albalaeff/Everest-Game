import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";

import {
  SURE_FOOTED,
  WALKING,
  along,
  choice,
  climbFrom,
  climberScreen,
  readTheDisclaimer,
  savedPlayer,
  seen,
  setOffChecked,
} from "./climb";
import type { SavedClimb } from "./climb";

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

/** The crux's face of ice in content/route/icefall.json: across, and along the ground on the
 * ledge at its foot. */
const CRUX = { x: 214.5, onTheLedge: 514 };

/** The climb on the crux's ledge, the player with a second ice tool in their pack and the
 * expedition's chance set so that no step slips: the story goes as told. */
function onTheCruxLedge(climb: SavedClimb): void {
  savedPlayer(climb).along = CRUX.onTheLedge;
  climb.random = [...SURE_FOOTED];
  for (const pack of climb.rules.packs?.climbers ?? []) {
    if (pack.id === "player") {
      pack.items["ice-tool"] = 1;
    }
  }
}

/** Turns the head `pitch` radians up from level, facing as it does. */
async function lookUp(page: Page, pitch: number): Promise<void> {
  const [yaw = 0] = ((await drawn(page)).facing ?? "0 0").split(" ").map(Number);
  await page.evaluate(
    ([turn, up]) => {
      window.everest.look?.(turn ?? 0, up ?? 0);
    },
    [yaw, pitch],
  );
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

  test("leaves a boot's print in the snow where it comes down, and none on the moraine's stones (#352)", async ({
    page,
  }) => {
    // On the stones of Base Camp's moraine, a few seconds' walk short of the glacier's snow,
    // which begins 20.5 m along the ground.
    await climbFrom(
      page,
      (climb) => {
        savedPlayer(climb).along = 12;
      },
      "/?3d",
    );
    await expect
      .poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN)
      .toBeGreaterThan(2);
    const slope = page.locator("#slope");
    const underfoot = (): Promise<readonly (string | null)[]> =>
      page.evaluate(() => {
        const { underfoot = null, printed = null } =
          document.querySelector<HTMLElement>("#slope")?.dataset ?? {};
        return [underfoot, printed];
      });

    await page.keyboard.down("KeyW");
    await expect.poll(underfoot, WALKING).toEqual(["rock 0.000", "false"]);
    // On the snow each boot sinks in a little, as the hour has it, and leaves its print.
    await expect
      .poll(async () => (await underfoot()).join(" "), DRAWN)
      .toMatch(/^snow 0\.0[1-9]\d true$/);
    await page.keyboard.up("KeyW");
    expect(Number(await slope.getAttribute("data-prints"))).toBeGreaterThan(0);
    expect(Number(await slope.getAttribute("data-steps"))).toBeGreaterThan(3);
  });

  test("is heard from real recordings: the boots on the moraine's stones, then in the snow, the wind all round and the climber's own breath (#371)", async ({
    page,
  }) => {
    await climbFrom(
      page,
      (climb) => {
        savedPlayer(climb).along = 12;
      },
      "/?3d",
    );
    await expect
      .poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN)
      .toBeGreaterThan(2);
    const heard = (kinds: readonly string[]): Promise<number> =>
      page.evaluate(
        (asked) => {
          const played = window.everest.heard?.() ?? {};
          return asked.reduce((sum, kind) => sum + (played[kind] ?? 0), 0);
        },
        [...kinds],
      );

    // Sound starts on the player's first key, as browsers ask, and the walk is heard.
    await page.keyboard.down("KeyW");
    await expect.poll(() => heard(["rock"]), DRAWN).toBeGreaterThan(0);
    await expect.poll(() => heard(["snow-cold", "snow-soft"]), DRAWN).toBeGreaterThan(0);
    await page.keyboard.up("KeyW");
    await expect.poll(() => heard(["wind"]), DRAWN).toBe(1);
    await expect.poll(() => heard(["breath-in", "breath-out"]), DRAWN).toBeGreaterThan(0);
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

  test("climbs onto the crux's ice on the tools, each mouse button its own hand's, a ring on the ice where the next pick goes and how it would bite, and each pick's scar left on the ice (#344)", async ({
    page,
  }) => {
    await climbFrom(page, onTheCruxLedge, "/?3d");
    await expect
      .poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN)
      .toBeGreaterThan(2);
    const slope = page.locator("#slope");

    // Along the ledge to the foot of the ice.
    await page.keyboard.down("KeyW");
    await expect.poll(async () => (await seen(page, "player"))?.x ?? 0, WALKING).toBe(CRUX.x);
    await page.keyboard.up("KeyW");

    // The ring where a pick would go, as high up the ice as they look (#372): sound ice in reach
    // looking up it, the band of brittle ice above it and full stretch poorly craning right up,
    // and none looking away from the ice.
    await lookUp(page, 0.3);
    await expect(slope).toHaveAttribute("data-mark", "sound", DRAWN);
    await lookUp(page, 1);
    await expect(slope).toHaveAttribute("data-mark", "poor", DRAWN);
    const [atTheIce = 0] = ((await drawn(page)).facing ?? "0 0").split(" ").map(Number);
    await page.evaluate((yaw) => window.everest.look?.(yaw, 0.3), atTheIce + Math.PI / 2);
    await expect(slope).toHaveAttribute("data-mark", "none", DRAWN);
    await page.evaluate((yaw) => window.everest.look?.(yaw, 0), atTheIce);

    // The right button swings the right hand's tool where they look, and the left the left
    // hand's, the right's staying in the ice.
    await lookUp(page, 0.3);
    await page.mouse.click(320, 180, { button: "right" });
    await expect
      .poll(async () => (await seen(page, "player"))?.pickHands, WALKING)
      .toEqual(["right"]);
    await lookUp(page, 0.2);
    await page.mouse.click(320, 180);
    await expect
      .poll(async () => (await seen(page, "player"))?.pickHands, WALKING)
      .toEqual(["left", "right"]);
    expect(await seen(page, "player")).toMatchObject({ onIce: true, falling: false });
    // Each pick that went in has cracked the ice where it struck.
    await expect
      .poll(async () => Number((await slope.getAttribute("data-scars")) ?? 0), DRAWN)
      .toBeGreaterThanOrEqual(2);
  });

  test("shows no marks on the ice once climbing on the tools is learnt (#344)", async ({
    page,
  }) => {
    await page.addInitScript(() => {
      window.localStorage.setItem("everest.coach", JSON.stringify(["walk", "on-ice"]));
    });
    await climbFrom(page, onTheCruxLedge, "/?3d");
    await expect
      .poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN)
      .toBeGreaterThan(2);
    await page.keyboard.down("KeyW");
    await expect.poll(async () => (await seen(page, "player"))?.x ?? 0, WALKING).toBe(CRUX.x);
    await page.keyboard.up("KeyW");
    await lookUp(page, 0.3);
    const frames = Number((await drawn(page)).frames ?? 0);
    await expect
      .poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN)
      .toBeGreaterThan(frames + 1);

    await expect(page.locator("#slope")).toHaveAttribute("data-mark", "none");
  });

  test("flies off the climber's eyes with the god mode, the climb hearing none of its keys, and lands the climber on the route under it (#330)", async ({
    page,
  }) => {
    await readTheDisclaimer(page, "/?3d&god");
    await choice(page, "Alone").click();
    await climberScreen(page).getByRole("button", { name: "Climb" }).click();
    await setOffChecked(page);
    await page.waitForFunction(() => "everest" in window && window.everest.fly !== undefined);
    await expect
      .poll(async () => Number((await drawn(page)).frames ?? 0), DRAWN)
      .toBeGreaterThan(2);
    const slope = page.locator("#slope");
    const start = await along(page, "player");
    const camera = async (): Promise<number[]> =>
      ((await slope.getAttribute("data-camera")) ?? "").split(" ").map(Number);
    const [, , eyes = 0] = await camera();
    // V takes the camera off the eyes, and W flies it up the valley, towards −z: the climber
    // stays where they stand.
    await page.keyboard.press("KeyV");
    await expect(slope).toHaveAttribute("data-flying", "true", DRAWN);
    await expect(page.locator("#flight")).toContainText("L lands here");
    await page.keyboard.down("KeyW");
    await expect.poll(async () => (await camera())[2] ?? 0, DRAWN).toBeLessThan(eyes - 3);
    await page.keyboard.up("KeyW");
    expect(await along(page, "player")).toBeCloseTo(start, 1);
    // A script flies it over a place, and L puts the climber down on the route under it.
    await page.evaluate(() => window.everest.fly?.over(400, 20, 1));
    await page.keyboard.press("KeyL");
    await expect(slope).toHaveAttribute("data-flying", "false", DRAWN);
    await expect(page.locator("#flight")).toBeHidden();
    // Metres along the ground, as the god mode counts them.
    const landed = () => page.evaluate(() => window.everest.god?.where.along ?? 0);
    await expect.poll(landed, DRAWN).toBeGreaterThan(397);
    expect(await landed()).toBeLessThan(403);
  });

  test("jumars up a fixed line on a ladder, the jumar in a hand and sliding up the rope the climber hangs on, and lets go of it (#329)", async ({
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
    // At the foot of the upper wall's ladder, its fixed line beside it, nothing to jolt the story.
    await page.evaluate(() => {
      window.everest.god?.immortal(true);
      window.everest.god?.calm();
      window.everest.god?.teleport("ladder:upper-wall");
    });
    const slope = page.locator("#slope");
    // Clipped to the line: the carabiner and the jumar on its rope, the hands free, the ropes
    // moving by their physics.
    await expect(slope).toHaveAttribute("data-rope", "rope rope", DRAWN);
    await expect(slope).toHaveAttribute("data-hands", "free free");
    await expect(slope).toHaveAttribute("data-ropes", "moving");
    const height = async (): Promise<number> =>
      Number(((await slope.getAttribute("data-camera")) ?? "").split(" ")[1] ?? 0);
    const before = await height();
    // Space takes the jumar in hand, holding the rope in it, and W climbs on it.
    await page.keyboard.down("Space");
    await page.keyboard.down("KeyW");
    await expect(slope).toHaveAttribute("data-hands", /jumar/, DRAWN);
    await expect(slope).toHaveAttribute("data-rope", /held/, DRAWN);
    await expect.poll(height, DRAWN).toBeGreaterThan(before + 0.5);
    await page.keyboard.up("KeyW");
    await page.keyboard.up("Space");
    // Let go, the jumar stays on the rope, and the hands are free.
    await expect(slope).toHaveAttribute("data-hands", "free free", DRAWN);
    await expect(slope).toHaveAttribute("data-rope", "rope rope", DRAWN);
  });

  test("steps off the trail with the keys to the sides, as far as the ground lets them, and back onto it", async ({
    page,
  }) => {
    await openTheIcefallIn3d(page);
    const start = await along(page, "player");
    const side = async (): Promise<number> =>
      page.evaluate(() => Number(document.querySelector<HTMLElement>("#slope")?.dataset.side));
    await page.keyboard.down("KeyD");
    await expect.poll(side, WALKING).toBeGreaterThan(1.5);
    await page.keyboard.up("KeyD");
    expect(await along(page, "player")).toBeCloseTo(start, 1);
    const off = await side();
    await page.keyboard.down("KeyA");
    await expect.poll(side, WALKING).toBeLessThan(off - 1);
    await page.keyboard.up("KeyA");
  });
});
