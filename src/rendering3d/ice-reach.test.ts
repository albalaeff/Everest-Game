import { describe, expect, it } from "vitest";

import { type Point, Terrain } from "../physics";
import { type Bite, IceReach } from "./ice-reach";

/** Flat ground to a wall of ice 6 m high at x = 20, its foot 20 m along the ground, and flat
 * above it from its lip, 26 m along. */
const GROUND = new Terrain([
  [0, 0],
  [20, 0],
  [20, 6],
  [40, 6],
]);
const FACE = { foot: 20, top: 26 };

/** How a pick bites, by the physics' rules (`Climber.reaches`, `Climber.bitesPoorly`), for feet
 * `feet` high: from a lock-off's 1.4 m to full reach's 2.2 m above them on the face, or anywhere
 * within that reach over its lip, half a metre past it; poorly above full stretch's 2 m, or in a
 * band of brittle ice. */
function ice(feet: number, brittle?: { from: number; to: number }) {
  return {
    point: (along: number): Point => GROUND.point(along),
    bite(at: Point): Bite {
      const { along } = GROUND.nearest(at);
      const onFace = along >= FACE.foot && along <= FACE.top;
      const over = along > FACE.top && along <= FACE.top + 0.5;
      const rise = at.y - feet;
      if ((!onFace && !over) || rise < (over ? 0 : 1.4) - 1e-9 || rise > 2.2 + 1e-9) {
        return null;
      }
      const inBand = brittle !== undefined && along >= brittle.from && along <= brittle.to;
      return rise > 2 + 1e-9 || inBand ? "poor" : "sound";
    },
  };
}

describe("IceReach", () => {
  it("puts a pick as high up the face as it bites soundly when the climber looks up it", () => {
    const reach = new IceReach(ice(0));

    expect(reach.spot(FACE, 0, 0.5)).toMatchObject({ bite: "sound", over: false });
    expect(reach.spot(FACE, 0, 0.5)?.at.y).toBeCloseTo(2, 9);
    expect(reach.spot(FACE, 0, 0.3)?.at.y).toBeCloseTo(2, 9);
    expect(reach.spot(FACE, 0, 0.8)?.at.y).toBeCloseTo(2, 9);
  });

  it("puts it lower as they look down at the ice in front of them, down to a lock-off's height", () => {
    const reach = new IceReach(ice(0));

    const level = reach.spot(FACE, 0, 0);
    const down = reach.spot(FACE, 0, -0.5);

    expect(level?.bite).toBe("sound");
    expect(level?.at.y).toBeCloseTo(1.4 + (0.35 / 0.65) * 0.6, 1);
    expect(level?.along).toBeCloseTo(20 + (level?.at.y ?? 0), 9);
    expect(down?.at.y).toBeCloseTo(1.4, 9);
  });

  it("puts it at full stretch, where it bites poorly, as they crane right up", () => {
    const reach = new IceReach(ice(0));

    const craning = reach.spot(FACE, 0, 0.95);
    const craned = reach.spot(FACE, 0, 1.3);

    expect(craning?.bite).toBe("poor");
    expect(craning?.at.y).toBeCloseTo(2.1, 9);
    expect(craned).toMatchObject({ bite: "poor", over: false });
    expect(craned?.at.y).toBeCloseTo(2.2, 9);
  });

  it("goes over a band of brittle ice in reach, and shows it to a look that's not as high", () => {
    // The band from 1.5 m to 1.8 m up the face.
    const reach = new IceReach(ice(0, { from: 21.5, to: 21.8 }));

    const up = reach.spot(FACE, 0, 0.5);
    const level = reach.spot(FACE, 0, 0);

    expect(up?.bite).toBe("sound");
    expect(up?.at.y).toBeCloseTo(2, 9);
    expect(level?.bite).toBe("poor");
  });

  it("stays under a band of brittle ice that full stretch only reaches into", () => {
    // The band from 1.9 m up the face to its top: soundly only below it.
    const reach = new IceReach(ice(0, { from: 21.9, to: 26 }));

    const up = reach.spot(FACE, 0, 0.5);

    expect(up?.bite).toBe("sound");
    expect(up?.at.y).toBeCloseTo(1.88, 9);
  });

  it("plants it over the lip once the lip is in sound reach, as they look up at it", () => {
    const reach = new IceReach(ice(4));

    const up = reach.spot(FACE, 4, 0.5);
    const level = reach.spot(FACE, 4, 0);

    expect(up).toMatchObject({ bite: "sound", over: true });
    expect(up?.at.x).toBeCloseTo(20.3, 9);
    expect(up?.at.y).toBeCloseTo(6, 9);
    expect(up?.along).toBeCloseTo(26.3, 9);
    expect(level).toMatchObject({ bite: "sound", over: false });
    expect(level?.at.y).toBeLessThan(6);
  });

  it("keeps it on the face while the lip is only in reach at full stretch", () => {
    const reach = new IceReach(ice(3.9));

    const up = reach.spot(FACE, 3.9, 0.5);
    const craned = reach.spot(FACE, 3.9, 1.3);

    expect(up).toMatchObject({ bite: "sound", over: false });
    expect(up?.at.y).toBeCloseTo(5.9, 9);
    expect(craned).toMatchObject({ bite: "poor", over: false });
  });

  it("plants it over the lip with the face all under their reach, and nowhere out of it", () => {
    expect(new IceReach(ice(5.5)).spot(FACE, 5.5, -0.5)).toMatchObject({
      bite: "sound",
      over: true,
    });
    expect(new IceReach(ice(-5)).spot(FACE, -5, 0.5)).toBeNull();
  });

  it("finds its height up a face that rises the other way along the ground", () => {
    const ground = new Terrain([
      [0, 6],
      [20, 6],
      [20, 0],
      [40, 0],
    ]);
    const reach = new IceReach({
      point: (along) => ground.point(along),
      bite: (at) => (at.y >= 1.4 - 1e-9 && at.y <= 2 + 1e-9 ? "sound" : null),
    });

    const up = reach.spot({ foot: 26, top: 20 }, 0, 0.5);

    expect(up?.at.y).toBeCloseTo(2, 9);
    expect(up?.along).toBeCloseTo(24, 9);
  });
});
