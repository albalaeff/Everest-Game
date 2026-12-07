import { describe, expect, it } from "vitest";

import { SimulationClock } from "../simulation";
import type { ClimberId, GameAction } from "../simulation";
import type { SlopeLayout, SlopeSettings } from "./slope-physics";
import { Climb } from "./testing/climb";
import { TestMountain } from "./testing/test-mountain";

const { walk } = Climb;
const { CALM, DEEP_SNOW } = TestMountain;

/** The steps in `seconds`. */
const steps = (seconds: number): number => Math.round(seconds * SimulationClock.STEPS_PER_SECOND);

/** A walk across the glacier, its `share` of the walk, as far as `to` (#338). */
const across = (climber: ClimberId, share: number, to: number): GameAction => ({
  kind: "across",
  climber,
  share,
  to,
});

/** Anna alone on `TestMountain.FLAT`, `along` it: its ground is bare ice from 40 m to 50, and
 * stones from 50 to 60. */
const onTheFlat = (along: number): SlopeLayout => ({
  ...TestMountain.FLAT.layout([{ id: "anna", along }], [], [], undefined, [{ from: 40, to: 50 }]),
  stones: [{ from: 50, to: 60 }],
});

/** Anna on the flat at `from`, `side` metres to the right of the trail's middle, its snow as soft
 * as `softness`. */
const standing = (settings: SlopeSettings, softness: number, side: number, from = 10): Climb => {
  const climb = new Climb(settings, onTheFlat(from), 1, { now: softness });
  if (side !== 0) {
    climb.play(steps(2 * Math.abs(side)), [across("anna", Math.sign(side), side)]);
  }
  return climb;
};

/** How far Anna walks up the flat in `seconds` from `from`, `side` metres to the right of the
 * trail's middle, in snow as soft as `softness`. */
const walked = (
  settings: SlopeSettings,
  softness: number,
  side: number,
  from = 10,
  seconds = 5,
): number => {
  const climb = standing(settings, softness, side, from);
  const start = climb.physics.climber("anna").x;
  climb.play(steps(seconds), [walk("anna", "right")]);
  return climb.physics.climber("anna").x - start;
};

/**
 * Deep snow (#357): down the trail's middle hundreds of boots have packed the snow, and a boot
 * sinks a centimetre into it; off the trail nobody has, and it goes in deeper, deeper still as the
 * sun softens it. Walking costs the more the deeper a boot sinks (Pandolf's terrain factor), so
 * Anna, at the same effort, walks slower off the trail than on it: a little in the night's frost,
 * a quarter slower in the afternoon's soft snow. On the trail she keeps the pace the route's hours
 * are fitted to, and on bare ice and stones there's no snow to slow her.
 */
describe("Walking through deep snow (#357)", () => {
  it("keeps the trail's pace down its packed middle, however soft the snow", () => {
    const pace = walked(CALM, 0, 0);

    expect(pace).toBeCloseTo(5, 9);
    for (const softness of [0, 0.5, 1]) {
      expect(walked(DEEP_SNOW, softness, 0)).toBe(pace);
    }
  });

  it("walks slower off the trail, a twentieth in the night's frost and a quarter in soft snow", () => {
    const firm = walked(CALM, 0, 3);
    const frozen = walked(DEEP_SNOW, 0, 3);
    const soft = walked(DEEP_SNOW, 1, -3);

    expect(firm).toBeCloseTo(5, 9);
    expect(frozen / firm).toBeCloseTo(Math.sqrt((1.3 + 0.082) / (1.3 + 0.082 * 3)), 9);
    expect(soft / firm).toBeCloseTo(Math.sqrt((1.3 + 0.082 * 5) / (1.3 + 0.082 * 20)), 9);
    expect(soft).toBeLessThan(0.77 * firm);
  });

  it("works as hard off the trail as on it, for the slower walk", () => {
    const on = standing(DEEP_SNOW, 1, 0);
    const off = standing(DEEP_SNOW, 1, 3);
    on.play(steps(1), [walk("anna", "right")]);
    off.play(steps(1), [walk("anna", "right")]);

    expect(off.physics.climber("anna").exertion).toBe(on.physics.climber("anna").exertion);
  });

  it("walks across the glacier slower too, once past the trodden trench", () => {
    const firm = new Climb(CALM, onTheFlat(10));
    const soft = new Climb(DEEP_SNOW, onTheFlat(10), 1, { now: 1 });
    for (const climb of [firm, soft]) {
      climb.play(steps(2), [across("anna", 1, 10)]);
    }
    const side = soft.physics.climber("anna").side;

    expect(firm.physics.climber("anna").side).toBeCloseTo(2, 9);
    expect(side).toBeLessThan(1.8);
    expect(side).toBeGreaterThan(2 * 0.76);
  });

  it("isn't slowed off the trail on bare ice or stones, where there's no snow", () => {
    expect(walked(DEEP_SNOW, 1, 3, 41)).toBeCloseTo(5, 9);
    expect(walked(DEEP_SNOW, 1, 3, 51)).toBeCloseTo(5, 9);
  });

  it("keeps the stones through a save", () => {
    const climb = standing(DEEP_SNOW, 1, 3, 51);
    const resumed = new Climb(DEEP_SNOW, climb.expedition.save(), 1, { now: 1 });
    climb.play(steps(2), [walk("anna", "right")]);
    resumed.play(steps(2), [walk("anna", "right")]);

    expect(resumed.physics.climber("anna")).toEqual(climb.physics.climber("anna"));
    expect(climb.physics.climber("anna").x).toBeCloseTo(53, 9);
  });
});
