import { expect, test } from "@playwright/test";
import type { Locator, Page } from "@playwright/test";

import { goOnWithTheClimb, openTheGame } from "./climb";

/**
 * The slope as the page draws it. Playwright can't read a WebGL canvas, so the scene writes what
 * it draws into `#slope`'s data attributes, and `window.everest.pixelAt` reads a pixel back.
 * It's drawn as a new device starts, not on the other stories' Low (playwright.config.ts), but in
 * their clear sky: a new climb's weather turns from its seed (#272), and about one climb in ten
 * set off under a cloudy night, which the night's stories here don't expect.
 */
test.use({
  storageState: async ({ baseURL }, use) => {
    const origin = new URL(baseURL ?? "http://localhost:4173").origin;
    const localStorage = [{ name: "everest.weather", value: "clear" }];
    await use({ cookies: [], origins: [{ origin, localStorage }] });
  },
});

/** What the scene says of itself in `#slope`'s data attributes. */
async function drawn(page: Page, what: string): Promise<string> {
  return (await page.locator("#slope").getAttribute(`data-${what}`)) ?? "";
}

async function number(page: Page, what: string): Promise<number> {
  return Number(await drawn(page, what));
}

/** A pair of metres, as `data-camera` and `data-climber` give them. */
async function pair(page: Page, what: string): Promise<[number, number]> {
  const [x, y] = (await drawn(page, what)).split(" ").map(Number);
  return [x ?? Number.NaN, y ?? Number.NaN];
}

/** Red, green, blue and alpha at a point of the canvas. */
async function pixel(page: Page, x: number, y: number): Promise<readonly number[]> {
  return page.evaluate((point) => window.everest.pixelAt(point.x, point.y), { x, y });
}

async function brightness(page: Page, x: number, y: number): Promise<number> {
  const [red = 0, green = 0, blue = 0] = await pixel(page, x, y);
  return (red + green + blue) / 3;
}

/** Whether a point shows the night's ground: navy, bluer than the purple of the far faces, and
 * lighter than the night behind it (#125); under the climber at the start, the moraine Base Camp
 * stands on (#172). */
async function nightGround(page: Page, x: number, y: number): Promise<boolean> {
  const [red = 0, green = 0, blue = 0] = await pixel(page, x, y);
  return blue - red > 40 && (red + green + blue) / 3 > 45;
}

/** How many of the points are darker than `below`: a snowflake may be over one of them. */
async function darkAmong(page: Page, points: readonly [number, number][], below: number) {
  let dark = 0;
  for (const [x, y] of points) {
    if ((await brightness(page, x, y)) < below) {
      dark += 1;
    }
  }
  return dark;
}

/** How many of the points are brighter than `above`: a star may be behind one of them. */
async function brightAmong(page: Page, points: readonly [number, number][], above: number) {
  let bright = 0;
  for (const [x, y] of points) {
    if ((await brightness(page, x, y)) > above) {
      bright += 1;
    }
  }
  return bright;
}

function graphics(page: Page): Locator {
  return page.locator("#graphics");
}

async function waitForFrames(page: Page, atLeast: number): Promise<void> {
  await expect.poll(() => number(page, "frames"), { timeout: 15_000 }).toBeGreaterThan(atLeast);
}

test.describe("on a screen of 630 by 360", () => {
  // 630 wide puts the camera's anchor at a whole pixel, 210: a third from the left.
  test.use({ viewport: { width: 630, height: 360 } });

  test("the slope is drawn in a canvas that fills the screen, frame after frame", async ({
    page,
  }) => {
    await openTheGame(page);

    const canvas = page.locator("#slope canvas");
    await expect(canvas).toBeVisible();
    const box = await canvas.boundingBox();
    expect(box).toMatchObject({ x: 0, y: 0, width: 630, height: 360 });
    await waitForFrames(page, 10);
    await expect(page.locator("#fps")).toHaveText(/^\d+ fps$/, { timeout: 15_000 });
  });

  test("the night is dark above, the ground navy under the climber's feet, and their headlamp lights it ahead", async ({
    page,
  }) => {
    await openTheGame(page);
    await waitForFrames(page, 1);

    const sky: [number, number][] = [
      [500, 8],
      [540, 8],
      [580, 8],
    ];
    expect(await darkAmong(page, sky, 90)).toBeGreaterThanOrEqual(2);
    expect(await nightGround(page, 210, 260)).toBe(true);
    // The beam comes down to the ground about 5 m ahead of the climber: 90 px right of the anchor.
    expect(await brightness(page, 300, 218)).toBeGreaterThan(
      (await brightness(page, 210, 260)) + 40,
    );
  });

  test("the picture knows the hour and the weather: night, and clear, as the climb sets off", async ({
    page,
  }) => {
    await openTheGame(page);
    await waitForFrames(page, 1);

    expect(await drawn(page, "phase")).toBe("night");
    expect(await drawn(page, "weather")).toBe("clear");
  });

  test("every climber in the expedition is drawn, and the camera starts on the player", async ({
    page,
  }) => {
    await openTheGame(page);
    await waitForFrames(page, 1);

    expect(await drawn(page, "climbers")).toBe("2");
    expect(await pair(page, "climber")).toEqual([10, 0]);
    expect(await pair(page, "camera")).toEqual([10, 0]);
  });

  test("the player's climber has no mark over it while only their Sherpa shares the screen", async ({
    page,
  }) => {
    await openTheGame(page);
    await waitForFrames(page, 1);

    // The camera is on the player at (10, 0), 18 px a metre; a head is 1.77 m, 32 px, over the
    // feet, and a mark's middle would be 10 px over the head: in a crowd of four alone (`Crowd`).
    const [x = 0, y = 0] = await page.evaluate(() => window.everest.climberAt("player"));
    const middle = { x: 210 + (x - 10) * 18, y: 216 - y * 18 - 42 };
    const overTheHead: [number, number][] = [
      [middle.x, middle.y],
      [middle.x - 2, middle.y - 2],
      [middle.x + 2, middle.y - 2],
    ];
    expect(await drawn(page, "climbers")).toBe("2");
    expect(await brightAmong(page, overTheHead, 200)).toBeLessThanOrEqual(1);
  });

  test("the camera follows the climber as they walk, and settles on them", async ({
    page,
    hasTouch,
  }) => {
    test.skip(hasTouch, "a PC's story");
    await openTheGame(page);
    await waitForFrames(page, 1);

    await page.keyboard.down("KeyD");
    await expect.poll(async () => (await pair(page, "climber"))[0]).toBeGreaterThan(10.5);
    await page.keyboard.up("KeyD");

    const [climberX] = await pair(page, "climber");
    expect(climberX).toBeGreaterThan(10.5);
    await expect
      .poll(async () => {
        const [cameraX] = await pair(page, "camera");
        return Math.abs(cameraX - climberX);
      })
      .toBeLessThan(0.05);
  });

  test("a click lands on the slope where the camera shows it, to the centimetre", async ({
    page,
    hasTouch,
  }) => {
    test.skip(hasTouch, "a PC's story");
    await openTheGame(page);
    await waitForFrames(page, 1);

    // The anchor is 12 m below the top of the screen; 90 px to the right of it is 5 m. Below the
    // climber's feet, the click is the crampons'. The left button is the left hand's (#344).
    await page.mouse.click(210, 0);
    await page.mouse.click(300, 216);
    await page.mouse.click(201, 234);

    await expect(page.locator("#received li")).toHaveText([
      "tool crampons 9.5 -1 left",
      "tool ice-axe 15 0 left",
      "tool ice-axe 10 12 left",
    ]);
  });
});

test.describe("the view, 10 to 100 m of slope on a screen of 630 by 360", () => {
  test.use({ viewport: { width: 630, height: 360 } });

  /** Waits for the glide to end on `metres` of slope from the top of the screen to the bottom. */
  async function settledOn(page: Page, metres: number): Promise<void> {
    await expect(page.locator("#slope")).toHaveAttribute("data-metres-high", metres.toFixed(2));
  }

  test("a click lands where it's drawn at every level", async ({ page, hasTouch }) => {
    test.skip(hasTouch, "a PC's story");
    await openTheGame(page);
    await waitForFrames(page, 1);
    const levels = [
      { key: "KeyX", metres: 10, change: "closer" },
      { key: "KeyZ", metres: 20, change: "farther" },
      { key: "KeyZ", metres: 50, change: "farther" },
      { key: "KeyZ", metres: 100, change: "farther" },
    ];
    const expected: string[] = [];

    for (const { key, metres, change } of levels) {
      await page.keyboard.press(key);
      await settledOn(page, metres);
      // The anchor, (210, 216), is 0.6 of the screen's metres below its top. 90 px to its right
      // are a quarter of them, and 9 px to its left and 18 below, a fortieth and a twentieth.
      await page.mouse.click(210, 0);
      await page.mouse.click(300, 216);
      await page.mouse.click(201, 234);
      expect(await nightGround(page, 210, 260)).toBe(true);
      expected.push(
        `view ${change}`,
        `tool ice-axe 10 ${0.6 * metres} left`,
        `tool ice-axe ${10 + metres / 4} 0 left`,
        `tool crampons ${10 - metres / 40} ${-metres / 20} left`,
      );
    }

    await expect(page.locator("#received li")).toHaveText(expected.reverse());
  });

  test("the wheel, Z and X and the buttons change it, and the device keeps it", async ({
    page,
    hasTouch,
  }) => {
    test.skip(hasTouch, "a PC's story");
    await openTheGame(page);
    await waitForFrames(page, 1);
    const readout = page.locator("#controls .view output");
    await expect(readout).toHaveText("20 m");

    await page.mouse.move(400, 200);
    await page.mouse.wheel(0, 100);
    await expect(readout).toHaveText("50 m");
    await page.keyboard.press("KeyZ");
    await expect(readout).toHaveText("100 m");
    await page.keyboard.press("KeyZ");
    await expect(readout).toHaveText("100 m");
    await page.locator('[data-control="view-closer"]').click();
    await expect(readout).toHaveText("50 m");
    await settledOn(page, 50);
    await goOnWithTheClimb(page);

    await expect(page.locator("#controls .view output")).toHaveText("50 m");
    await waitForFrames(page, 1);
    await settledOn(page, 50);
  });

  test("a phone's buttons change it", async ({ page, hasTouch }) => {
    test.skip(!hasTouch, "a phone's story");
    await openTheGame(page);
    await waitForFrames(page, 1);
    const readout = page.locator("#controls .view output");

    await page.locator('[data-control="view-farther"]').tap();
    await expect(readout).toHaveText("50 m");
    await settledOn(page, 50);
    await page.locator('[data-control="view-closer"]').tap();
    await page.locator('[data-control="view-closer"]').tap();

    await expect(readout).toHaveText("10 m");
    await settledOn(page, 10);
  });
});

test.describe("the graphics setting", () => {
  test("starts on High on a PC: every layer and all the snow", async ({ page, hasTouch }) => {
    test.skip(hasTouch, "a PC's story");
    await openTheGame(page);
    await waitForFrames(page, 1);

    await expect(graphics(page)).toHaveText("Graphics: High");
    expect(await drawn(page, "layers")).toBe("7");
    expect(await drawn(page, "flakes")).toBe("300");
  });

  test("starts on Medium on a phone: fewer layers and less snow", async ({ page, hasTouch }) => {
    test.skip(!hasTouch, "a phone's story");
    await openTheGame(page);
    await waitForFrames(page, 1);

    await expect(graphics(page)).toHaveText("Graphics: Medium");
    expect(await drawn(page, "layers")).toBe("5");
    expect(await drawn(page, "flakes")).toBe("120");
  });

  test("works the glacier's ice out on High, a strip a frame, and keeps Low's flat layers", async ({
    page,
    hasTouch,
  }) => {
    test.skip(hasTouch, "a PC's story");
    // Its fifty strips at one a frame, at a headless browser's few frames a second.
    test.slow();
    await openTheGame(page);

    await expect(page.locator("#slope")).toHaveAttribute("data-glacier", "worked", {
      timeout: 60_000,
    });
    await graphics(page).click();
    await expect(graphics(page)).toHaveText("Graphics: Low");
    await expect(page.locator("#slope")).toHaveAttribute("data-glacier", "flat");
  });

  test("steps through the levels at each press, and keeps the choice on the device", async ({
    page,
    hasTouch,
  }) => {
    test.skip(hasTouch, "a PC's story");
    // Two levels' layers built anew and the game opened twice: over half a minute of CI's
    // frames on a good runner, and past the minute on a slow one (#258).
    test.slow();
    await openTheGame(page);
    await waitForFrames(page, 1);

    await graphics(page).click();
    await expect(graphics(page)).toHaveText("Graphics: Low");
    await expect(page.locator("#slope")).toHaveAttribute("data-layers", "3");
    await expect(page.locator("#slope")).toHaveAttribute("data-flakes", "0");
    await graphics(page).click();
    await expect(graphics(page)).toHaveText("Graphics: Medium");
    await expect(page.locator("#slope")).toHaveAttribute("data-layers", "5");
    await expect(page.locator("#slope")).toHaveAttribute("data-flakes", "120");
    await goOnWithTheClimb(page);

    await expect(graphics(page)).toHaveText("Graphics: Medium");
    await waitForFrames(page, 1);
    expect(await drawn(page, "layers")).toBe("5");
  });
});
