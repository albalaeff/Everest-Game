import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import { Footsteps } from "./footsteps";
import type { StepHeard } from "./footsteps";
import { FakePlayer } from "./testing/fakes";

/** The player's own boot come down on the hard trail in the cold of the night, in full stride. */
function step(overrides: Partial<StepHeard> = {}): StepHeard {
  return {
    footing: "snow",
    sink: 0.01,
    softness: 0,
    own: true,
    distance: 1.6,
    pan: -0.06,
    pace: 1,
    ...overrides,
  };
}

/** The recordings played for `count` steps alike, each with how many times it was. */
function played(heard: StepHeard, count = 200): Map<string, number> {
  const player = new FakePlayer();
  const footsteps = new Footsteps(player, SeededRandom.fromSeed(3));
  for (let made = 0; made < count; made += 1) {
    expect(footsteps.play(heard)).toBe(true);
  }
  const times = new Map<string, number>();
  for (const kind of player.kinds) {
    times.set(kind, (times.get(kind) ?? 0) + 1);
  }
  return times;
}

describe("The boots' steps, heard (#352), from recordings (#371)", () => {
  it("plays the player's own steps under them, clear, where the picture puts each boot", () => {
    const mix = Footsteps.mix(step());

    expect(mix?.cutoff).toBeGreaterThan(15000);
    expect(mix?.pan).toBe(-0.06);
    expect(mix?.gain).toBeGreaterThan(0.3);
  });

  it("plays another climber's quieter and duller the farther off, and none past 40 m", () => {
    const near = Footsteps.mix(step({ own: false, distance: 3, pan: 0.6 }));
    const far = Footsteps.mix(step({ own: false, distance: 25, pan: 0.6 }));

    expect(far?.gain ?? 1).toBeLessThan((near?.gain ?? 0) / 3);
    expect(far?.cutoff ?? 0).toBeLessThan((near?.cutoff ?? 0) / 4);
    expect(near?.pan).toBe(0.6);
    expect(Footsteps.mix(step({ own: false, distance: 45 }))).toBeNull();
  });

  it("plays one recording a step, never two at once, which would sound like two boots", () => {
    const player = new FakePlayer();
    const footsteps = new Footsteps(player, SeededRandom.fromSeed(3));

    for (const softness of [0, 0.3, 0.5, 0.8, 1]) {
      footsteps.play(step({ softness }));
    }
    for (const footing of ["ice", "rock", "rung", "face"] as const) {
      footsteps.play(step({ footing }));
    }

    expect(player.kinds).toHaveLength(9);
    expect(player.kinds.slice(5)).toEqual(["ice", "rock", "rung", "face"]);
  });

  it("crunches in the cold, and goes soft in more of the steps the more the sun softens the snow", () => {
    const night = played(step({ softness: 0 }));
    const morning = played(step({ softness: 0.3 }));
    const noon = played(step({ softness: 1 }));

    expect([...night.keys()]).toEqual(["snow-cold"]);
    expect([...noon.keys()]).toEqual(["snow-soft"]);
    expect(morning.get("snow-soft") ?? 0).toBeGreaterThan(30);
    expect(morning.get("snow-soft") ?? 0).toBeLessThan(morning.get("snow-cold") ?? 0);
  });

  it("plays a boot sunk deep in the snow louder, not lower", () => {
    const deep = Footsteps.mix(step({ sink: 0.2 }));
    const trail = Footsteps.mix(step({ sink: 0.01 }));

    expect(deep?.gain ?? 0).toBeGreaterThan((trail?.gain ?? 1) * 1.3);
    const player = new FakePlayer();
    new Footsteps(player, SeededRandom.fromSeed(3)).play(step({ sink: 0.2 }));
    expect(player.of("snow-cold")[0]?.rate ?? 0).toBeGreaterThan(0.96);
  });

  it("plays a shuffle quieter than a stride", () => {
    expect(Footsteps.mix(step({ pace: 0.1 }))?.gain ?? 1).toBeLessThan(
      (Footsteps.mix(step({ pace: 1 }))?.gain ?? 0) * 0.7,
    );
  });

  it("plays each step a little louder or quieter and faster or slower than the last", () => {
    const player = new FakePlayer();
    const footsteps = new Footsteps(player, SeededRandom.fromSeed(3));

    for (let count = 0; count < 20; count += 1) {
      footsteps.play(step({ footing: "ice" }));
    }

    const gains = player.of("ice").map(({ gain }) => gain);
    const rates = player.of("ice").map(({ rate }) => rate);
    expect(Math.max(...gains) / Math.min(...gains)).toBeGreaterThan(1.2);
    expect(Math.max(...rates)).toBeLessThanOrEqual(1.03);
    expect(Math.min(...rates)).toBeGreaterThanOrEqual(0.97);
    expect(Math.max(...rates) - Math.min(...rates)).toBeGreaterThan(0.03);
  });

  it("plays nothing before the player has pressed, clicked or touched", () => {
    const footsteps = new Footsteps(new FakePlayer(false), SeededRandom.fromSeed(3));

    expect(footsteps.play(step())).toBe(false);
  });
});
