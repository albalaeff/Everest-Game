import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import type { AirHeard } from "./air";
import { GlacierSounds } from "./glacier-sounds";
import { FakePlayer } from "./testing/fakes";

/** Outside, at `warmth`. */
function air(warmth: number, inside = 0): AirHeard {
  return { wind: 0.2, blowing: 0, inside, stove: false, tent: null, warmth, asleep: false };
}

function glacier(seed = 2): { sounds: GlacierSounds; player: FakePlayer } {
  const player = new FakePlayer();
  return { sounds: new GlacierSounds(player, SeededRandom.fromSeed(seed)), player };
}

/** An hour of the glacier at `warmth`, a frame at a time. */
function hour(sounds: GlacierSounds, warmth: number): void {
  for (let frame = 0; frame < 60 * 60 * 20; frame += 1) {
    sounds.listen(1 / 20, air(warmth));
  }
}

describe("The glacier (#371)", () => {
  it("is heard moving now and then in the cold of the night, and far more as the day warms it", () => {
    const night = glacier();
    const noon = glacier();

    hour(night.sounds, 0);
    hour(noon.sounds, 1);

    const near = (player: FakePlayer): number =>
      player.kinds.filter((kind) => ["creak", "crack", "groan"].includes(kind)).length;
    expect(near(night.player)).toBeGreaterThan(10);
    expect(near(night.player)).toBeLessThan(45);
    expect(near(noon.player)).toBeGreaterThan(near(night.player) * 3);
  });

  it("hears a serac come down far off now and then by day, as a dull rumble", () => {
    const { sounds, player } = glacier(9);

    hour(sounds, 1);

    const falls = player.plays.filter(({ kind }) =>
      ["collapse", "avalanche", "slough"].includes(kind),
    );
    expect(falls.length).toBeGreaterThan(3);
    expect(falls.length).toBeLessThan(30);
    for (const { mix } of falls) {
      expect(mix.cutoff).toBeLessThan(5000);
      expect(mix.gain).toBeLessThan(0.15);
      expect(mix.echo).toBeGreaterThan(0.3);
    }
  });

  it("cracks and groans over a serac that begins to go, and it comes down", () => {
    const { sounds, player } = glacier();

    expect(
      sounds.hazard({ kind: "serac", phase: "warning", own: false, distance: 20, pan: 0.5 }),
    ).toBe(true);
    expect(player.kinds).toEqual(["crack", "groan"]);
    expect(player.of("groan")[0]?.after).toBeGreaterThan(0);
    expect(player.of("crack")[0]?.gain).toBeGreaterThan(0.4);

    sounds.hazard({ kind: "serac", phase: "falling", own: false, distance: 20, pan: 0.5 });
    expect(player.kinds).toContain("collapse");
  });

  it("hears an avalanche's slab break off high above, and its roar, and a snow bridge go", () => {
    const { sounds, player } = glacier();

    sounds.hazard({ kind: "avalanche", phase: "warning", own: false, distance: 300, pan: -0.6 });
    sounds.hazard({ kind: "avalanche", phase: "falling", own: false, distance: 250, pan: -0.6 });
    sounds.hazard({ kind: "crevasse", phase: "falling", own: false, distance: 5, pan: 0 });

    expect(player.kinds).toEqual(["crack", "avalanche", "slough"]);
  });

  it("is muffled sat in a tent", () => {
    const outside = glacier();
    const inside = glacier();

    outside.sounds.hazard({ kind: "serac", phase: "falling", own: false, distance: 50, pan: 0 }, 0);
    inside.sounds.hazard({ kind: "serac", phase: "falling", own: false, distance: 50, pan: 0 }, 1);

    const [out] = outside.player.of("collapse");
    const [into] = inside.player.of("collapse");
    expect(into?.cutoff ?? 20000).toBeLessThan((out?.cutoff ?? 0) * 0.5);
    expect(into?.gain ?? 1).toBeLessThan(out?.gain ?? 0);
  });
});
